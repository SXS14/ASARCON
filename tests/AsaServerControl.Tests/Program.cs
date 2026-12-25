using AsaServerControl.Core;
using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

static void Check(bool result, string name)
{
    if (!result) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name);
}
static void Throws<T>(Action action, string name) where T : Exception
{
    try { action(); }
    catch (T) { Console.WriteLine("PASS: " + name); return; }
    throw new Exception("FAIL: " + name);
}

Check(RconTarget.NormalizeHost(" 192.168.1.20 ") == "192.168.1.20", "LAN IPv4 target");
Check(RconTarget.NormalizeHost("ARK-SERVER") == "ark-server", "Computer name target");
Check(RconTarget.NormalizeHost("localhost") == "127.0.0.1", "Localhost normalized");
Check(RconTarget.NormalizeHost("[::1]") == "::1" &&
    RconTarget.DisplayEndpoint("::1", 27020) == "[::1]:27020", "IPv6 endpoint formatting");
Check(RconTarget.IsLoopbackHost("localhost") && RconTarget.IsLoopbackHost("::1") &&
    !RconTarget.IsLoopbackHost("192.168.1.20") && !RconTarget.IsLoopbackHost("ark-server"),
    "Local process actions only for loopback targets");
Throws<ArgumentException>(() => RconTarget.NormalizeHost("http://192.168.1.20"), "Reject URL as host");
Throws<ArgumentException>(() => RconTarget.NormalizeHost("192.168.1.20:27020"), "Reject embedded port");
Throws<ArgumentException>(() => RconTarget.NormalizeHost("0.0.0.0"), "Reject unspecified remote address");
Throws<ArgumentException>(() => RconTarget.NormalizeHost("192.168.1.999"), "Reject malformed IPv4");

Check(AsaRules.ParseIds("929420, 931874;929420\n933975")
    .SequenceEqual(new[] { "929420", "931874", "933975" }), "Ordered mod IDs and de-duplication");
Throws<ArgumentException>(() => AsaRules.ParseIds("12,foo"), "Reject invalid project IDs");
Throws<ArgumentException>(() => AsaRules.ParseIds("0"), "Reject zero project ID");
Check(AsaRules.BuildLaunchArguments("TheIsland_WP?listen -mods=11,22 -log -passivemods=11", true, ["99", "88"])
    == "TheIsland_WP?listen -log -passivemods=11 -mods=99,88", "Replace only standalone mod argument");
Check(AsaRules.BuildLaunchArguments("TheIsland_WP?listen -mods=11,22 -log", false, ["99"])
    == "TheIsland_WP?listen -mods=11,22 -log", "Preserve arguments when not overriding mods");
Check(AsaRules.BuildLaunchArguments("ScorchedEarth_WP \"-mods=11,22\" -log", true, ["12"])
    == "ScorchedEarth_WP -log -mods=12", "Handle quoted mod argument");
Check(!AsaRules.BuildLaunchArguments("TheIsland_WP?listen -mods=11 -log", true, []).Contains("-mods="),
    "Empty managed list removes old mod argument");
Check(AsaRules.BuildLaunchArguments("\"TheIsland_WP?SessionName=My -mods=11 Server\" -mods=22 -log", true, ["99"])
    == "\"TheIsland_WP?SessionName=My -mods=11 Server\" -log -mods=99", "Preserve quoted session argument");
Check(AsaRules.ImportModIds("TheIsland_WP -mods=11,12 -passivemods=11").SequenceEqual(new[] { "11", "12" }), "Import mods only");
Throws<ArgumentException>(() => AsaRules.BuildLaunchArguments("TheIsland_WP?ServerAdminPassword=secret", false, []),
    "Reject persisted credentials");
Throws<ArgumentException>(() => AsaRules.ChatText("hi\nDoExit"), "Reject multiline chat");
string eos = "1234567890abcdef1234567890abcdef";
var players = AsaRules.ParsePlayers($"1. Doe, Jane, {eos}\r\n2. Alex, 1234567890abcdef1234567890abcdee");
Check(players.Count == 2 && players[0].Name == "Doe, Jane" && players[0].Id == eos, "ASA EOS player parser");
Check(AsaRules.ParsePlayers("No Players Connected").Count == 0, "Empty player list");
Check(AsaRules.NewChatLines(["a", "b"], ["b", "c"]).SequenceEqual(new[] { "c" }), "Rolling chat overlap");
Check(AsaRules.ValidEos(eos) && !AsaRules.ValidEos("12345"), "EOS validation");

// Use an isolated test directory, never the user's real ASARCON profile.
string testFolder = Path.Combine(Path.GetTempPath(), "ASARCON-test-" + Guid.NewGuid().ToString("N"));
string testProfilePath = Path.Combine(testFolder, "nested", "profile.json");
try
{
    var settings = new Profile { Host = "192.168.1.20", Port = 27021, ExePath = "", SaveDelaySeconds = 25,
        Arguments = "TheIsland_WP?listen -log", Mods = [new ModEntry("929420")],
        RememberPassword = true };
    ProfileStore.SaveTo(testProfilePath, settings);
    Check(File.Exists(testProfilePath), "Create profile and missing parent folders");
    var restored = ProfileStore.LoadFrom(testProfilePath);
    Check(restored.Host == "192.168.1.20" && restored.Port == 27021 && restored.ExePath == "" && restored.SaveDelaySeconds == 25 &&
        restored.Mods.Single().Id == "929420", "Remote profile host and port round trip does not require server EXE");
    string legacyPath = Path.Combine(testFolder, "legacy.json");
    File.WriteAllText(legacyPath, "{\"Port\":27020}");
    Check(ProfileStore.LoadFrom(legacyPath).Host == RconTarget.DefaultHost, "Legacy profile defaults to local host");
    Check(Path.GetFileName(Path.GetDirectoryName(ProfileStore.PathName)) == "ASARCON",
        "New ASARCON settings folder");

    if (OperatingSystem.IsWindows())
    {
        const string fakePassword = "DPAPI-test-Only-2026!ä";
        settings.ProtectedRconPassword = WindowsPasswordProtector.Protect(fakePassword);
        Check(settings.ProtectedRconPassword.Length > 0 && settings.ProtectedRconPassword != fakePassword,
            "DPAPI protected password is not plaintext");
        ProfileStore.SaveTo(testProfilePath, settings);
        Check(!File.ReadAllText(testProfilePath).Contains(fakePassword, StringComparison.Ordinal),
            "Cleartext password absent from written JSON");
        var passwordProfile = ProfileStore.LoadFrom(testProfilePath);
        Check(WindowsPasswordProtector.Unprotect(passwordProfile.ProtectedRconPassword) == fakePassword,
            "Windows DPAPI current-user password round trip");

        settings.RememberPassword = false;
        Throws<ArgumentException>(() => ProfileStore.SaveTo(testProfilePath, settings),
            "Reject writing retained ciphertext while remember is disabled");
        settings.ProtectedRconPassword = "";
        ProfileStore.SaveTo(testProfilePath, settings);
        var forgotten = ProfileStore.LoadFrom(testProfilePath);
        Check(!forgotten.RememberPassword && forgotten.ProtectedRconPassword == "",
            "Forget password persists without stored credential");
    }
    else Console.WriteLine("SKIP: Windows-only DPAPI tests.");
}
finally { if (Directory.Exists(testFolder)) Directory.Delete(testFolder, recursive: true); }

byte[] packet = RconClient.Encode(7, 2, "ListPlayers");
Check(BinaryPrimitives.ReadInt32LittleEndian(packet) == 21 &&
    BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(4)) == 7 &&
    packet[^1] == 0 && packet[^2] == 0, "Source RCON wire encoding");

using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
CancellationToken ct = timeout.Token;
using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
int port = ((IPEndPoint)listener.LocalEndpoint).Port;
Task mock = Task.Run(async () =>
{
    using TcpClient socket = await listener.AcceptTcpClientAsync(ct);
    using NetworkStream stream = socket.GetStream();
    var auth = await RconClient.ReadPacketAsync(stream, ct);
    Check(auth.Type == 3 && Encoding.UTF8.GetString(auth.Body) == "test-password", "Mock server receives auth");
    await stream.WriteAsync(RconClient.Encode(auth.Id, 0, ""), ct);
    byte[] authReply = RconClient.Encode(auth.Id, 2, "");
    await stream.WriteAsync(authReply.AsMemory(0, 3), ct);
    await Task.Delay(30, ct);
    await stream.WriteAsync(authReply.AsMemory(3), ct);
    var command = await RconClient.ReadPacketAsync(stream, ct);
    Check(command.Type == 2 && Encoding.UTF8.GetString(command.Body) == "ListPlayers", "Mock server receives command");
    await stream.WriteAsync(RconClient.Encode(command.Id, 0, "first "), ct);
    await Task.Delay(80, ct);
    await stream.WriteAsync(RconClient.Encode(command.Id, 0, "second"), ct);
    var save = await RconClient.ReadPacketAsync(stream, ct);
    Check(Encoding.UTF8.GetString(save.Body) == "SaveWorld", "RCON-only shutdown saves first");
    await stream.WriteAsync(RconClient.Encode(save.Id, 0, "SaveWorld accepted"), ct);
    var stop = await RconClient.ReadPacketAsync(stream, ct);
    Check(Encoding.UTF8.GetString(stop.Body) == "DoExit", "Mock server receives DoExit");
    // The old send-only implementation closed TCP immediately. Simulate a
    // server that needs the connection to remain open before acting.
    await Task.Delay(500, ct);
    Check(!socket.Client.Poll(0, SelectMode.SelectRead),
        "RCON stays connected while server processes DoExit");
    // Dispose socket without sending an RCON reply as a real shutdown can do.
}, ct);
using var client = new RconClient();
await client.ConnectAsync("127.0.0.1", port, "test-password", ct);
Check(client.IsAuthenticated, "Authentication with split TCP frame");
Check(client.Host == "127.0.0.1" && client.Port == port && client.IsLocalConnection, "Authenticated target and peer tracked");
Check(await client.ExecuteAsync("ListPlayers", ct) == "first second", "Collect multipart response");
await RconShutdown.SaveAndExitAsync(client, TimeSpan.Zero, _ => { }, _ => { }, ct);
Check(!client.IsAuthenticated, "RCON-only SaveWorld and DoExit tolerates server-initiated disconnect without EXE");
await mock;

// A server may reply to DoExit before it actually shuts down. Verify we
// receive that response and do not close the connection prematurely ourselves.
var replySeen = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
Task replyMock = Task.Run(async () =>
{
    using TcpClient socket = await listener.AcceptTcpClientAsync(ct);
    using NetworkStream stream = socket.GetStream();
    var auth = await RconClient.ReadPacketAsync(stream, ct);
    await stream.WriteAsync(RconClient.Encode(auth.Id, 2, ""), ct);
    var save = await RconClient.ReadPacketAsync(stream, ct);
    Check(Encoding.UTF8.GetString(save.Body) == "SaveWorld", "SaveWorld before exit reply");
    await stream.WriteAsync(RconClient.Encode(save.Id, 0, ""), ct);
    var stop = await RconClient.ReadPacketAsync(stream, ct);
    Check(Encoding.UTF8.GetString(stop.Body) == "DoExit", "DoExit after empty SaveWorld response");
    await stream.WriteAsync(RconClient.Encode(stop.Id, 0, "Shutdown requested"), ct);
    await replySeen.Task.WaitAsync(ct);
    Check(!socket.Client.Poll(0, SelectMode.SelectRead),
        "Connection survives DoExit reply until server closes");
}, ct);
await client.ConnectAsync("localhost", port, "test-password", ct);
var log = new List<string>();
await RconShutdown.SaveAndExitAsync(client, TimeSpan.Zero, log.Add, _ => { }, ct);
Check(client.IsAuthenticated && log.Contains("Shutdown requested"), "DoExit response logged using normal receive path");
replySeen.TrySetResult(true);
await replyMock;
await client.DisconnectAsync();

Task rejectMock = Task.Run(async () =>
{
    using TcpClient socket = await listener.AcceptTcpClientAsync(ct);
    using NetworkStream stream = socket.GetStream();
    _ = await RconClient.ReadPacketAsync(stream, ct);
    await stream.WriteAsync(RconClient.Encode(-1, 2, ""), ct);
}, ct);
try { await client.ConnectAsync("127.0.0.1", port, "wrong", ct); throw new Exception("FAIL: wrong password accepted"); }
catch (UnauthorizedAccessException) { Check(!client.IsAuthenticated, "Rejected authentication"); }
await rejectMock;
Console.WriteLine("\nAll smoke tests passed. No real game server was contacted.");
