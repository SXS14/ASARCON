using AsaServerControl.Core;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace AsaServerControl;

public partial class MainWindow : Window
{
    private readonly RconClient rcon = new();
    private readonly LocalServer local = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly ObservableCollection<ModEntry> mods = [];
    private readonly ObservableCollection<string> favorites = [];
    private readonly List<string> history = [];
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private int historyCursor;
    private List<string> previousChat = [];
    private bool busy, polling, closed;
    private Profile savedProfile = new();
    private bool profileLoadFailed, passwordRestoreFailed, settingsReady;
    private DateTime nextPlayers = DateTime.MinValue, nextChat = DateTime.MinValue;
    private CancellationToken Ct => lifetime.Token;

    public MainWindow()
    {
        InitializeComponent();
        ModGrid.ItemsSource = mods;
        FavoriteList.ItemsSource = favorites;
        timer.Tick += PollTick;
        SettingsPath.Text = "Settings file: " + ProfileStore.PathName;
    }

    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        string? sourcePath = null;
        try
        {
            Profile p = ProfileStore.Load(out sourcePath);
            savedProfile = p;
            bool validSavedHost = RconTarget.TryNormalizeHost(p.Host, out string loadedHost);
            HostInput.Text = validSavedHost ? loadedHost : p.Host ?? "";
            PortInput.Text = p.Port.ToString(CultureInfo.InvariantCulture);
            ExeInput.Text = p.ExePath ?? "";
            ArgsInput.Text = p.Arguments ?? "";
            SaveDelayInput.Text = p.SaveDelaySeconds.ToString(CultureInfo.InvariantCulture);
            OverrideMods.IsChecked = p.OverrideMods;
            RememberPassword.IsChecked = p.RememberPassword;
            foreach (var mod in p.Mods ?? []) mods.Add(mod);
            foreach (var favorite in p.Favorites ?? []) favorites.Add(favorite);
            if (p.RememberPassword && !string.IsNullOrEmpty(p.ProtectedRconPassword) &&
                validSavedHost && p.Port is >= 1 and <= 65535)
            {
                try
                {
                    PasswordInput.Password = WindowsPasswordProtector.Unprotect(p.ProtectedRconPassword);
                    CredentialStatus.Text = "Remembered password restored for this Windows user.";
                }
                catch (Exception)
                {
                    passwordRestoreFailed = true;
                    CredentialStatus.Text = "Password could not be restored by Windows. Enter it again and save.";
                    Activity("Windows could not restore the stored RCON password. Re-enter it; the old protected value was not removed.");
                }
            }
            if (sourcePath is null || !string.Equals(sourcePath, ProfileStore.PathName, StringComparison.OrdinalIgnoreCase))
            {
                // Create a usable profile on first launch, or migrate a readable
                // legacy profile. Never overwrite an unreadable existing profile.
                try { SaveProfile(automatic: true); }
                catch (Exception ex) { ReportSaveError(ex); }
            }
            else
                SettingsPath.Text = "Settings file: " + ProfileStore.PathName + "\nLoaded saved profile.";
        }
        catch (Exception ex)
        {
            profileLoadFailed = true;
            MessageBox.Show(this, "Could not load profile. It will not be overwritten automatically. Use Save settings to replace it if desired.\n" + ex.Message, "Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        settingsReady = true;
        NavigateTo(string.IsNullOrWhiteSpace(PasswordInput.Password) ? "Settings" : "Overview");
        UpdateConnection();
        UpdateMonitor();
        Activity("Ready. Connect to the configured server to enable RCON.");
        timer.Start();
    }

    private void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (busy && !Confirm("A task is running. Closing cancels the remaining steps; an already-sent command may still take effect. Close anyway?"))
        { e.Cancel = true; return; }
        if (!profileLoadFailed)
        {
            try { SaveProfile(automatic: true); }
            catch (Exception ex)
            {
                ReportSaveError(ex);
                if (!Confirm("Settings could not be saved. Close without saving?\n" + ex.Message))
                { e.Cancel = true; return; }
            }
        }
        closed = true;
        timer.Stop();
        lifetime.Cancel();
        rcon.Dispose();
        // The ASA process intentionally stays alive when this tool closes.
    }

    private void Navigate(object sender, RoutedEventArgs e) => NavigateTo((string)((Button)sender).Tag);
    private void NavigateTo(string page)
    {
        foreach (UIElement item in Pages.Children) item.Visibility = Visibility.Collapsed;
        UIElement target = page switch {
            "Console" => ConsolePage, "Players" => PlayersPage, "Chat" => ChatPage,
            "Administration" => AdministrationPage, "Mods" => ModsPage, "Settings" => SettingsPage,
            _ => OverviewPage
        };
        target.Visibility = Visibility.Visible;
        foreach (Button button in Navigation.Children)
        {
            bool selected = (string)button.Tag == page;
            button.Background = selected ? Brush("#29463F") : Brushes.Transparent;
            button.Foreground = selected ? Brush("#92E8D3") : Brush("#D4E1E5");
            button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private static Brush Brush(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;
    private void Status(string text) { if (!closed) StatusLine.Text = text; }
    private static void Append(TextBox box, string line)
    {
        // Keep long-running sessions bounded; no chat or admin command is written to disk.
        if (box.Text.Length > 180_000) box.Text = box.Text[^120_000..];
        box.AppendText(line + Environment.NewLine);
        box.ScrollToEnd();
    }
    private string Stamp => DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    private void Activity(string text)
    {
        if (closed) return;
        Append(ActivityLog, $"[{Stamp}] {text}");
        Status(text);
    }
    private void ConsoleLine(string text)
    {
        if (!closed) Append(ConsoleLog, $"[{Stamp}] {text}");
    }
    private bool Confirm(string question) => MessageBox.Show(this, question, "Confirm action",
        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private async Task Act(Func<Task> operation, string description)
    {
        if (busy || closed) return;
        busy = true;
        Shell.IsEnabled = false;
        BusyBar.Visibility = Visibility.Visible;
        Status(description);
        try
        {
            while (polling) await Task.Delay(50, Ct);
            await operation();
        }
        catch (OperationCanceledException) when (closed || Ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!closed)
            {
                Activity("Error: " + ex.Message);
                ConsoleLine("ERROR: " + ex.Message);
                MessageBox.Show(this, ex.Message, "ASARCON", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            busy = false;
            if (!closed)
            {
                Shell.IsEnabled = true;
                BusyBar.Visibility = Visibility.Collapsed;
                UpdateConnection();
                UpdateMonitor();
            }
        }
    }
    private Task ActSync(Action operation, string description) =>
        Act(() => { operation(); return Task.CompletedTask; }, description);

    private string ReadHost() => RconTarget.NormalizeHost(HostInput.Text);

    private void EndpointInputChanged(object sender, TextChangedEventArgs e)
    {
        if (!settingsReady || closed) return;
        // A remembered credential belongs to the previously selected endpoint.
        // Never forward it automatically after the address or port changes.
        PasswordInput.Password = "";
        passwordRestoreFailed = false;
        CredentialStatus.Text = "Endpoint changed. Enter the RCON password for this server again.";
        PlayerIdInput.Clear();
        ChatRecipient.Clear();
        previousChat.Clear();
        UpdateConnection();
        UpdateMonitor();
    }

    private bool LocalTargetAllowed() =>
        RconTarget.IsLoopbackHost(HostInput.Text) &&
        (!rcon.IsAuthenticated || rcon.IsLocalConnection);

    private void RequireLocalTarget()
    {
        if (!LocalTargetAllowed())
            throw new InvalidOperationException("This action requires a local loopback target (127.0.0.1 or localhost). Remote servers can be managed via RCON, but local process actions are disabled.");
    }

    private int ReadPort() => int.TryParse(PortInput.Text, out int port) && port is >= 1 and <= 65535
        ? port : throw new ArgumentException("Enter a valid RCON TCP port (1–65535).");
    private int ReadDelay() => int.TryParse(SaveDelayInput.Text, out int seconds) && seconds is >= 5 and <= 120
        ? seconds : throw new ArgumentException("Enter a save delay between 5 and 120 seconds.");
    private string ReadExe() => ExeInput.Text.Trim().Trim('"');
    private string LaunchArgs() => AsaRules.BuildLaunchArguments(ArgsInput.Text,
        OverrideMods.IsChecked == true, mods.Select(m => m.Id));

    private void SaveProfile(bool automatic = false)
    {
        if (profileLoadFailed)
        {
            if (automatic)
            {
                Activity("Automatic profile save skipped: an existing profile could not be loaded. Use Save settings to replace it.");
                return;
            }
            if (!Confirm("An existing settings file could not be loaded. Replace it with the current settings?")) return;
        }

        var warnings = new List<string>();
        bool validHost = RconTarget.TryNormalizeHost(HostInput.Text, out string host);
        bool validPort = int.TryParse(PortInput.Text, out int port) && port is >= 1 and <= 65535;
        bool endpointValid = validHost && validPort;
        bool previousEndpointValid = RconTarget.TryNormalizeHost(savedProfile.Host, out string previousHost)
            && savedProfile.Port is >= 1 and <= 65535;
        int delay;
        if (automatic)
        {
            if (!endpointValid)
            {
                host = previousEndpointValid ? previousHost : RconTarget.DefaultHost;
                port = previousEndpointValid ? savedProfile.Port : 27020;
                warnings.Add("Invalid RCON host or port: previous/default endpoint retained.");
            }
            delay = int.TryParse(SaveDelayInput.Text, out int d) && d is >= 5 and <= 120
                ? d : savedProfile.SaveDelaySeconds is >= 5 and <= 120 ? savedProfile.SaveDelaySeconds : 15;
            if (!int.TryParse(SaveDelayInput.Text, out d) || d is < 5 or > 120)
                warnings.Add("Invalid save delay: previous/default value retained.");
        }
        else
        {
            host = ReadHost();
            port = ReadPort();
            delay = ReadDelay();
        }
        bool sameEndpoint = previousEndpointValid &&
            host.Equals(previousHost, StringComparison.OrdinalIgnoreCase) && port == savedProfile.Port;
        string previousProtectedPassword = sameEndpoint ? savedProfile.ProtectedRconPassword ?? "" : "";

        // RCON settings are independent of a local EXE. Store a staged path
        // even if the file is currently absent; only Start/Restart validate it.
        string args = ArgsInput.Text.Trim();
        if (AsaRules.ContainsPasswordArgument(args) || args.Any(c => c is '\r' or '\n' or '\0'))
        {
            if (!automatic)
                throw new ArgumentException("Keep passwords in GameUserSettings.ini and use one line for launch arguments. Settings were not saved.");
            warnings.Add("Unsafe/multiline launch arguments were not saved; previous safe arguments retained.");
            args = savedProfile.Arguments ?? "";
            if (AsaRules.ContainsPasswordArgument(args) || args.Any(c => c is '\r' or '\n' or '\0')) args = "";
        }

        bool remember = RememberPassword.IsChecked == true;
        string protectedPassword = "";
        string? credentialWarning = null;
        if (remember)
        {
            string password = PasswordInput.Password;
            if (!endpointValid)
            {
                protectedPassword = previousProtectedPassword;
                credentialWarning = "New credentials were not saved because the endpoint is invalid; previous endpoint credentials were retained.";
            }
            else if (password.Length > 0)
            {
                try
                {
                    protectedPassword = WindowsPasswordProtector.Protect(password);
                    passwordRestoreFailed = false;
                }
                catch (Exception)
                {
                    protectedPassword = previousProtectedPassword;
                    credentialWarning = "Windows could not encrypt the new password. A previous protected value was retained only for the same endpoint.";
                }
            }
            else if (passwordRestoreFailed && sameEndpoint)
            {
                // A failure to decrypt under this account must not silently
                // destroy an existing encrypted credential. Uncheck Remember
                // and save explicitly if it should be removed.
                protectedPassword = previousProtectedPassword;
                credentialWarning = "Stored password could not be restored. Re-enter it to replace the protected value.";
            }
        }

        var data = new Profile {
            Host = host, Port = port, ExePath = ReadExe(), Arguments = args,
            SaveDelaySeconds = delay, OverrideMods = OverrideMods.IsChecked == true,
            RememberPassword = remember, ProtectedRconPassword = protectedPassword,
            Mods = mods.ToList(), Favorites = favorites.ToList()
        };
        ProfileStore.Save(data);
        savedProfile = data;
        profileLoadFailed = false;
        if (!remember) passwordRestoreFailed = false;
        SettingsPath.Text = "Settings file: " + ProfileStore.PathName + "\nLast saved: " + DateTime.Now.ToString("g");
        CredentialStatus.Text = credentialWarning ?? (!remember
            ? "Password retention disabled. No password is stored."
            : protectedPassword.Length > 0 ? "RCON password stored with Windows DPAPI (current user)." : "No RCON password entered.");
        UpdateConnection();
        Activity("Profile saved to " + ProfileStore.PathName);
        if (credentialWarning is not null) warnings.Add(credentialWarning);
        if (warnings.Count > 0)
        {
            string warning = string.Join(" ", warnings);
            Activity("Profile save notice: " + warning);
            if (!automatic)
                MessageBox.Show(this, warning, "Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ReportSaveError(Exception ex)
    {
        Activity("Settings save failed: " + ex.Message);
        SettingsPath.Text = "Settings file: " + ProfileStore.PathName + "\nSave failed: " + ex.Message;
    }

    private void UpdateConnection()
    {
        if (closed) return;
        bool connected = rcon.IsAuthenticated;
        ConnectionDot.Fill = connected ? Brush("#66D7BE") : Brush("#85949D");
        ConnectionStatus.Text = connected ? "RCON authenticated" : "RCON disconnected";
        string host = connected ? rcon.Host :
            RconTarget.TryNormalizeHost(HostInput.Text, out string normalized) ? normalized : "Invalid host";
        int port = connected ? rcon.Port : int.TryParse(PortInput.Text, out int n) && n is >= 1 and <= 65535 ? n : 0;
        Endpoint.Text = "  ·  " + (port > 0 ? RconTarget.DisplayEndpoint(host, port) : host + ":—");
        Endpoint.ToolTip = connected ? $"{rcon.Endpoint} (peer: {rcon.PeerAddress})" : Endpoint.Text.Trim();
        NavHost.Text = host;
        NavHost.ToolTip = host;
        NavPort.Text = port > 0 ? $"RCON :{port}" : "RCON :—";
        HostInput.IsReadOnly = connected;
        PortInput.IsReadOnly = connected;
        ConnectButton.IsEnabled = !connected;
        SettingsConnectButton.IsEnabled = !connected;
        DisconnectButton.IsEnabled = connected;

        bool localTarget = LocalTargetAllowed();
        ScopeLabel.Text = localTarget ? "Local server" : "Remote / LAN server";
        StartLocalButton.IsEnabled = localTarget;
        RestartLocalButton.IsEnabled = localTarget;
        AdminStartButton.IsEnabled = localTarget;
        AdminRestartButton.IsEnabled = localTarget;
        AdminOpenFolder.IsEnabled = localTarget;
        SettingsOpenFolder.IsEnabled = localTarget;
        LocalLaunchInputs.IsEnabled = localTarget;
        ActionsScope.Text = localTarget
            ? "Save World & Exit needs only RCON. Start / restart uses the executable and arguments in Settings."
            : "Remote RCON is available. Start / restart and local file actions are disabled for this target.";
        AdminActionsScope.Text = localTarget
            ? "Save World & Exit uses RCON only. Restart waits for the configured local process to exit."
            : "Use RCON to save and exit the remote server. Restart requires a separate remote service or management access.";
        if (!connected)
        {
            PlayerCount.Text = "—";
            PlayerRefresh.Text = "RCON required";
            PlayerListStatus.Text = "Disconnected. Connect to refresh.";
            PlayerGrid.ItemsSource = null;
        }
    }

    private void UpdateMonitor()
    {
        if (closed) return;
        if (!LocalTargetAllowed())
        {
            MonitorScope.Text = "Remote RCON target. Player count and RCON status are available; process metrics are not exposed by RCON.";
            ProcessState.Text = "Remote";
            ProcessState.Foreground = Brush("#D4E1E5");
            PidLabel.Text = "PID unavailable";
            CpuLabel.Text = "—";
            CpuBar.Value = 0;
            RamLabel.Text = "—";
            UptimeLabel.Text = "Uptime unavailable";
            return;
        }
        MonitorScope.Text = "Local process metrics and RCON status are monitored independently.";
        ServerSample sample = local.Sample();
        ProcessState.Text = sample.Status;
        ProcessState.Foreground = sample.Status == "Running" ? Brush("#66D7BE") : Brush("#D4E1E5");
        PidLabel.Text = sample.Pid.HasValue ? $"PID {sample.Pid}" : "PID —";
        CpuLabel.Text = sample.Cpu.HasValue ? $"{sample.Cpu.Value:F1}%" : "—";
        CpuBar.Value = sample.Cpu ?? 0;
        RamLabel.Text = sample.RamGiB.HasValue ? $"{sample.RamGiB.Value:F1} GiB" : "—";
        UptimeLabel.Text = sample.Uptime is TimeSpan t
            ? $"Uptime {(int)t.TotalDays}d {t.Hours:D2}h {t.Minutes:D2}m" : "Uptime —";
    }

    private async void PollTick(object? sender, EventArgs e)
    {
        if (closed) return;
        UpdateMonitor();
        if (busy || polling || !rcon.IsAuthenticated) return;
        polling = true;
        try
        {
            if (DateTime.UtcNow >= nextPlayers)
            {
                await RefreshPlayers(false);
                nextPlayers = DateTime.UtcNow.AddSeconds(10);
            }
            if (!busy && PollChat.IsChecked == true && DateTime.UtcNow >= nextChat && rcon.IsAuthenticated)
            {
                string reply = await rcon.ExecuteAsync("GetChat", Ct);
                nextChat = DateTime.UtcNow.AddSeconds(3);
                if (!string.IsNullOrWhiteSpace(reply) &&
                    !Regex.IsMatch(reply.Trim(), @"(?i)^(server received,?\s*but no response[!.]*|no (new )?(chat|messages)( messages)?[.!]?)\s*$"))
                {
                    if (AsaRules.CommandRejected(reply))
                    {
                        PollChat.IsChecked = false;
                        Activity("GetChat was rejected. Live polling disabled.");
                        ConsoleLine(reply);
                    }
                    else
                    {
                        var current = reply.Trim().Split('\n').Select(line => line.TrimEnd('\r')).ToList();
                        foreach (string line in AsaRules.NewChatLines(previousChat, current))
                            Append(ChatLog, $"[{Stamp}] {line}");
                        previousChat = current;
                    }
                }
                else previousChat.Clear();
            }
        }
        catch (Exception ex) { if (!closed) Activity("Polling stopped: " + ex.Message); }
        finally { polling = false; UpdateConnection(); }
    }

    private async void ConnectClicked(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(PasswordInput.Password))
        { NavigateTo("Settings"); PasswordInput.Focus(); Status("Enter your server admin password."); return; }
        await Act(async () =>
        {
            string host = ReadHost();
            int port = ReadPort();
            string endpoint = RconTarget.DisplayEndpoint(host, port);
            if (!RconTarget.IsLoopbackHost(host) &&
                !Confirm($"Connect to {endpoint}? RCON is unencrypted. Send the admin password only to your trusted server over a trusted LAN or VPN.")) return;
            await rcon.ConnectAsync(host, port, PasswordInput.Password, Ct);
            Activity("RCON authentication accepted: " + rcon.Endpoint);
            ConsoleLine($"RCON connected to {rcon.Endpoint} (peer: {rcon.PeerAddress}).");
            try { SaveProfile(automatic: true); }
            catch (Exception ex) { ReportSaveError(ex); MessageBox.Show(this, "RCON connected, but settings could not be saved.\n" + ex.Message, "ASARCON", MessageBoxButton.OK, MessageBoxImage.Warning); }
            nextPlayers = DateTime.MinValue; nextChat = DateTime.MinValue; previousChat.Clear();
            UpdateConnection();
            // An authenticated connection is already valid. The next timer fetches players/chat.
        }, "Connecting to RCON...");
    }

    private async void DisconnectClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        await rcon.DisconnectAsync();
        Activity("RCON disconnected.");
        PlayerGrid.ItemsSource = null;
    }, "Disconnecting...");

    private async Task<string> Send(string command, int timeout = 12)
    {
        ConsoleLine("> " + command);
        bool isExit = Regex.IsMatch(command, @"(?i)^\s*(?:(?:admin)?cheat\s+)?DoExit\s*$");
        string reply = await rcon.ExecuteAsync(command, Ct, timeout, allowPeerClose: isExit);
        ConsoleLine(string.IsNullOrWhiteSpace(reply)
            ? (isExit && !rcon.IsAuthenticated ? "(Server closed RCON connection after DoExit)" : "(empty RCON response)")
            : reply);
        Activity(isExit
            ? "DoExit sent; check the server console to verify shutdown."
            : "RCON response received: " + command.Split(' ')[0]);
        return reply;
    }

    private async Task SendChecked(string command, int timeout = 12)
    {
        string reply = await Send(command, timeout);
        if (AsaRules.CommandRejected(reply)) throw new IOException("Server rejected the command. Review the RCON console.");
    }

    private async Task SendRaw()
    {
        string command = CommandInput.Text.Trim();
        if (command.Length == 0) return;
        if (Regex.IsMatch(command, @"(?i)^\s*(?:(?:admin)?cheat\s+)?(DoExit|DoRestartLevel|DestroyWildDinos|DestroyAll\w*|BanPlayer|KickPlayer|Wipe\w*|DestroyTribe\w*)\b") &&
            !Confirm("Execute this potentially disruptive raw admin command?\n\n" + command))
            return;
        await Act(async () =>
        {
            if (history.Count == 0 || history[^1] != command) history.Add(command);
            if (history.Count > 100) history.RemoveAt(0);
            historyCursor = history.Count;
            await Send(command, 40);
            CommandInput.Clear();
        }, "Executing command...");
    }

    private async void SendClicked(object sender, RoutedEventArgs e) => await SendRaw();
    private async void CommandKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; await SendRaw(); }
        else if (e.Key == Key.Up && history.Count > 0)
        {
            e.Handled = true;
            historyCursor = Math.Max(0, historyCursor - 1);
            CommandInput.Text = history[historyCursor]; CommandInput.CaretIndex = CommandInput.Text.Length;
        }
        else if (e.Key == Key.Down && history.Count > 0)
        {
            e.Handled = true; historyCursor = Math.Min(history.Count, historyCursor + 1);
            CommandInput.Text = historyCursor == history.Count ? "" : history[historyCursor];
            CommandInput.CaretIndex = CommandInput.Text.Length;
        }
    }
    private void ClearConsoleClicked(object sender, RoutedEventArgs e) => ConsoleLog.Clear();
    private void ClearChatClicked(object sender, RoutedEventArgs e) => ChatLog.Clear();
    private async void SaveFavoriteClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        string value = CommandInput.Text.Trim();
        if (value.Length == 0 || value.Length > 4096 || value.Any(char.IsControl)) throw new ArgumentException("Enter one command to save.");
        if (Regex.IsMatch(value, @"(?i)(password|enablecheats|api[_ -]?key)")) throw new ArgumentException("Do not save commands containing credentials.");
        if (!favorites.Contains(value)) favorites.Add(value);
        SaveProfile();
    }, "Saving command...");
    private void LoadFavoriteClicked(object sender, RoutedEventArgs e)
    { if (FavoriteList.SelectedItem is string cmd) { CommandInput.Text = cmd; CommandInput.Focus(); CommandInput.CaretIndex = cmd.Length; } }
    private void FavoriteDoubleClick(object sender, MouseButtonEventArgs e) => LoadFavoriteClicked(sender, e);
    private async void RemoveFavoriteClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { if (FavoriteList.SelectedItem is string cmd) { favorites.Remove(cmd); SaveProfile(); } }, "Removing command...");

    private async Task RefreshPlayers(bool explicitRefresh)
    {
        string response = explicitRefresh
            ? await Send("ListPlayers") : await rcon.ExecuteAsync("ListPlayers", Ct);
        var players = AsaRules.ParsePlayers(response);
        string? selected = (PlayerGrid.SelectedItem as PlayerEntry)?.Id;
        PlayerGrid.ItemsSource = players;
        if (selected is not null) PlayerGrid.SelectedItem = players.FirstOrDefault(p => p.Id == selected);
        int nonEmpty = response.Split('\n').Count(line => !string.IsNullOrWhiteSpace(line));
        bool knownEmpty = Regex.IsMatch(response.Trim(), @"(?i)^no players(?: connected| online)?[.!]?$");
        // Use a count only when all non-empty lines were parsed or the server explicitly reports zero.
        bool exact = knownEmpty || (players.Count > 0 && players.Count == nonEmpty);
        PlayerCount.Text = exact ? players.Count.ToString() : "—";
        PlayerRefresh.Text = $"Updated {Stamp}";
        PlayerListStatus.Text = exact
            ? $"{players.Count} online · {Stamp}"
            : $"{players.Count} parsed · response format / count uncertain. Refresh to inspect raw output.";
        if (explicitRefresh && !exact) ConsoleLine("Player count not asserted: raw reply may use a different ASA format.");
    }
    private async void PlayersRefreshClicked(object sender, RoutedEventArgs e)
    { await Act(() => RefreshPlayers(true), "Refreshing players..."); }
    private void PlayerSelectionChanged(object sender, SelectionChangedEventArgs e)
    { if (PlayerGrid.SelectedItem is PlayerEntry player) PlayerIdInput.Text = player.Id; }

    private string PlayerId()
    {
        string id = PlayerIdInput.Text.Trim();
        if (!AsaRules.ValidEos(id)) throw new ArgumentException("Enter a 32-character ASA EOS ID.");
        return id;
    }
    private async void CopyIdClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { Clipboard.SetText(PlayerId()); Activity("EOS ID copied."); }, "Copying ID...");
    private async void PrivateMessageClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { ChatRecipient.Text = PlayerId(); NavigateTo("Chat"); }, "Opening chat...");

    private async Task Moderate(string verb)
    {
        await Act(async () =>
        {
            string id = PlayerId();
            if (!Confirm($"{verb} the player with EOS ID {id}?")) return;
            await SendChecked($"{verb}Player {id}");
            await RefreshPlayers(true);
        }, $"{verb} player...");
    }
    private async void KickClicked(object sender, RoutedEventArgs e) => await Moderate("Kick");
    private async void BanClicked(object sender, RoutedEventArgs e) => await Moderate("Ban");
    private async void UnbanClicked(object sender, RoutedEventArgs e) => await Moderate("Unban");

    private async Task SendChat(bool broadcast)
    {
        await Act(async () =>
        {
            string message = AsaRules.ChatText(ChatInput.Text);
            string recipient = ChatRecipient.Text.Trim();
            if (!broadcast && recipient.Length > 0 && !AsaRules.ValidEos(recipient))
                throw new ArgumentException("Enter a valid 32-character EOS ID or clear the private recipient.");
            if (broadcast && !Confirm("Broadcast this message to everyone on the server?")) return;
            string command = broadcast ? $"Broadcast {message}" : recipient.Length > 0
                ? $"ServerChatTo \"{recipient}\" {message}" : $"ServerChat {message}";
            await SendChecked(command);
            Append(ChatLog, $"[{Stamp}] [Sent via RCON{(broadcast ? " · broadcast" : recipient.Length > 0 ? " · private" : "")}] {message}");
            ChatInput.Clear();
        }, "Sending chat...");
    }
    private async void SendChatClicked(object sender, RoutedEventArgs e) => await SendChat(false);
    private async void BroadcastChatClicked(object sender, RoutedEventArgs e) => await SendChat(true);
    private async void ChatKeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; await SendChat(false); } }
    private async void AnnouncementClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        string message = AsaRules.ChatText(AnnouncementInput.Text);
        if (Confirm("Broadcast to all players?")) await SendChecked("Broadcast " + message);
    }, "Broadcasting...");
    private async void MotdClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        string message = AsaRules.ChatText(AnnouncementInput.Text);
        if (Confirm("Change the server message of the day?")) await SendChecked("SetMessageOfTheDay " + message);
    }, "Changing MOTD...");
    private async void SaveClicked(object sender, RoutedEventArgs e) => await Act(() => SendChecked("SaveWorld", 60), "Requesting world save...");
    private async void DinoWipeClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        if (Confirm("Destroy all wild dinosaurs? This cannot be undone and may cause a server lag spike. Tamed creatures are not targeted."))
            await SendChecked("DestroyWildDinos", 60);
    }, "Wild dino wipe...");
    private async void SetTimeClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        if (!TimeOnly.TryParseExact(TimeInput.Text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            throw new ArgumentException("Enter time in 24-hour HH:mm format.");
        await SendChecked("SetTimeOfDay " + time.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
    }, "Setting time of day...");
    private async void GameLogClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    { NavigateTo("Console"); await Send("GetGameLog", 25); }, "Retrieving game log...");

    // RCON-only shutdown: no executable path, arguments, process handle, or
    // local process discovery required. DoExit may disconnect without replying.
    private async void StopClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        if (!rcon.IsAuthenticated)
            throw new InvalidOperationException("Connect to RCON before saving and exiting the server.");
        int delay = ReadDelay();
        if (!Confirm($"Save world and exit the connected server ({rcon.Endpoint})? All players will disconnect.")) return;

        await RconShutdown.SaveAndExitAsync(rcon, TimeSpan.FromSeconds(delay), ConsoleLine, Activity, Ct);
        UpdateConnection();
        Activity(rcon.IsAuthenticated
            ? "DoExit response received; check the server console or process status to confirm shutdown."
            : "RCON disconnected after DoExit; check the server console or process status to confirm shutdown.");
    }, "Saving world and exiting via RCON...");

    // Managed restart still requires the exact local EXE and process. Never
    // force-kill, start a second server, or treat lost RCON as proof of exit.
    private async void RestartClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        RequireLocalTarget();
        string exe = ReadExe();
        LocalServer.ValidateExecutable(exe);
        using Process process = LocalServer.FindConfigured(exe)
            ?? throw new InvalidOperationException("Exactly one running ASA process must match the configured EXE. Use Detect running in Settings.");
        if (!rcon.IsAuthenticated || !rcon.IsLocalConnection || rcon.Port != ReadPort() ||
            !rcon.Host.Equals(ReadHost(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Connect to the configured local RCON port before restarting the server.");
        int delay = ReadDelay();
        string args = LaunchArgs();
        if (OverrideMods.IsChecked == true &&
            !Confirm("The staged mod list will replace the existing launch -mods argument. If mods are removed, modded assets may be lost. Have you backed up the world?")) return;
        if (!Confirm($"Save and restart PID {process.Id} using the launch arguments in Settings? All players will disconnect. Disable any external restart loop first.")) return;

        await RconShutdown.SaveAndExitAsync(rcon, TimeSpan.FromSeconds(delay), ConsoleLine, Activity, Ct,
            beforeExit: () =>
            {
                if (process.HasExited)
                    throw new IOException("The server exited before DoExit. No automatic restart was performed.");
            });
        UpdateConnection();
        Activity("DoExit sent; waiting for process exit (up to 3 minutes)...");
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        wait.CancelAfter(TimeSpan.FromMinutes(3));
        try { await process.WaitForExitAsync(wait.Token); }
        catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
        { throw new TimeoutException("Server did not exit within 3 minutes. Nothing was force-killed or restarted."); }
        Activity($"Server process {process.Id} exited (code {process.ExitCode}).");
        if (process.ExitCode != 0)
            throw new IOException("Server exited with a non-zero code. Check its logs before starting again.");
        int pid = LocalServer.Start(exe, args);
        Activity($"Server restarted: PID {pid}. Wait for game and mods to load, then Connect.");
    }, "Restarting local server...");

    private async void StartClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        RequireLocalTarget();
        string exe = ReadExe();
        LocalServer.ValidateExecutable(exe);
        string args = LaunchArgs();
        if (OverrideMods.IsChecked == true && !Confirm("The staged mod list will replace existing -mods. Confirm you have backed up your world.")) return;
        if (!Confirm("Launch the local ASA server with the configured arguments?")) return;
        await rcon.DisconnectAsync();
        int pid = LocalServer.Start(exe, args);
        Activity($"Server process launched (PID {pid}). Wait until it is ready, then Connect.");
    }, "Starting local server...");

    private async void SaveSettingsClicked(object sender, RoutedEventArgs e) => await ActSync(() => SaveProfile(), "Saving settings...");
    private async void OpenSettingsFolderClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        Directory.CreateDirectory(ProfileStore.FolderPath);
        OpenExternal(ProfileStore.FolderPath);
    }, "Opening settings folder...");
    private void BrowseClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select ASA dedicated server executable", Filter = "ASA dedicated server|ArkAscendedServer.exe", CheckFileExists = true };
        if (dialog.ShowDialog(this) == true) ExeInput.Text = dialog.FileName;
    }
    private async void DetectClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        RequireLocalTarget();
        ServerSample sample = local.Sample();
        if (string.IsNullOrWhiteSpace(sample.Exe)) throw new InvalidOperationException("Could not identify exactly one accessible running ASA server. Browse for its EXE.");
        ExeInput.Text = sample.Exe;
        Activity("Detected local server executable. Launch arguments must still be entered manually.");
    }, "Detecting server...");
    private async void PreviewArgsClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { MessageBox.Show(this, LaunchArgs(), "Managed launch arguments", MessageBoxButton.OK, MessageBoxImage.Information); }, "Previewing arguments...");
    private async void OpenFolderClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        RequireLocalTarget();
        string exe = ReadExe(); LocalServer.ValidateExecutable(exe);
        OpenExternal(Path.GetDirectoryName(exe)!);
    }, "Opening server folder...");
    private static void OpenExternal(string target) =>
        Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true })?.Dispose();

    private void AddIds(string text)
    {
        var ids = AsaRules.ParseIds(text);
        foreach (string id in ids)
            if (!mods.Any(mod => mod.Id == id)) mods.Add(new ModEntry(id));
        Activity($"Staged {mods.Count} unique mod IDs. Save the mod list to persist it.");
    }
    private async void ModAddClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { AddIds(ModIdInput.Text); ModIdInput.Clear(); }, "Adding mods...");
    private async void ModPreviousClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    { AddIds(AsaRules.PreviousMods); }, "Importing your previous mod IDs...");
    private async void ModImportClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        AddIds(string.Join(",", AsaRules.ImportModIds(ArgsInput.Text)));
    }, "Importing launch argument IDs...");
    private void MoveMod(int offset)
    {
        int i = ModGrid.SelectedIndex;
        if (i >= 0 && i + offset >= 0 && i + offset < mods.Count)
        {
            mods.Move(i, i + offset); ModGrid.SelectedIndex = i + offset;
            ModGrid.ScrollIntoView(ModGrid.SelectedItem);
        }
    }
    private void ModUpClicked(object sender, RoutedEventArgs e) => MoveMod(-1);
    private void ModDownClicked(object sender, RoutedEventArgs e) => MoveMod(1);
    private void ModRemoveClicked(object sender, RoutedEventArgs e)
    {
        if (ModGrid.SelectedItem is ModEntry mod && Confirm($"Remove mod {mod.Id} from the staged list? This does not change the live server."))
            mods.Remove(mod);
    }
    private async void ModCopyClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        if (mods.Count == 0) throw new InvalidOperationException("No staged mod IDs.");
        Clipboard.SetText(string.Join(",", mods.Select(m => m.Id))); Activity("Ordered mod IDs copied.");
    }, "Copying mod list...");
    private async void ModOpenClicked(object sender, RoutedEventArgs e) => await ActSync(() =>
    {
        if (ModGrid.SelectedItem is not ModEntry mod)
            throw new ArgumentException("Select a mod in the table first.");
        if (!Uri.TryCreate(mod.Website, UriKind.Absolute, out Uri? uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !(uri.Host == "www.curseforge.com" || uri.Host == "curseforge.com") ||
            !uri.AbsolutePath.StartsWith("/ark-survival-ascended/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Resolve the mod using your CurseForge API key first.");
        OpenExternal(uri.AbsoluteUri);
    }, "Opening CurseForge...");
    private async void ApiPortalClicked(object sender, RoutedEventArgs e) => await ActSync(() => OpenExternal("https://console.curseforge.com/"), "Opening API portal...");
    private async void ResolveModsClicked(object sender, RoutedEventArgs e) => await Act(async () =>
    {
        string key = CurseKey.Password.Trim();
        if (key.Length == 0) throw new ArgumentException("Enter your own CurseForge API key. It will not be persisted.");
        if (mods.Count == 0) throw new InvalidOperationException("Add mod IDs first.");
        int succeeded = 0;
        for (int i = 0; i < mods.Count; i++)
        {
            Status($"Resolving mod {i + 1} / {mods.Count}...");
            try { mods[i] = await ModLookup.ResolveAsync(mods[i].Id, key, Ct); succeeded++; }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Activity($"Mod {mods[i].Id}: {ex.Message}");
                if (ex.Message.Contains("HTTP 401") || ex.Message.Contains("HTTP 403") || ex.Message.Contains("HTTP 429")) break;
            }
        }
        Activity($"Resolved {succeeded} / {mods.Count} mods. Save the list to persist names.");
    }, "Looking up mods...");
}
