using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace CommanderX16
{
    internal sealed class GopherFixtureServer : IDisposable
    {
        private readonly TcpListener listener;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Fixture fixture;
        private readonly Action<string> log;
        private readonly bool atGetTiming;
        internal IPEndPoint Endpoint => (IPEndPoint)listener.LocalEndpoint;
        internal int Version => fixture.Version;
        internal bool TraceAtGetTiming => atGetTiming;

        internal GopherFixtureServer(string manifest, IPAddress address, int port, Action<string> log, bool atGetTiming)
        {
            this.log = log;
            this.atGetTiming = atGetTiming;
            using (var stream = File.OpenRead(manifest))
                fixture = (Fixture)new DataContractJsonSerializer(typeof(Fixture),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(stream);
            if (fixture.Schema != 1 || fixture.Version != 1 || fixture.Ending != "\r\n" ||
                fixture.Routes == null || fixture.Bodies == null)
                throw new InvalidDataException("Unsupported Gopher fixture. Choose a fixture v1 kit.");
            listener = new TcpListener(address, port);
            listener.Start(8);
            var cancellation = stop.Token;
            // Keep fixture timing independent of pool workers used by Windows emulator output.
            new Thread(() => Serve(cancellation))
            {
                IsBackground = true,
                Name = "Gopher fixture listener"
            }.Start();
        }

        private void Serve(CancellationToken cancellation)
        {
            try
            {
                while (!cancellation.IsCancellationRequested)
                {
                    using (var client = listener.AcceptTcpClient())
                    using (cancellation.Register(client.Close))
                    {
                        try { Reply(client, cancellation); }
                        catch (Exception error) when (error is IOException || error is ObjectDisposedException ||
                            error is SocketException || error is InvalidDataException || error is OperationCanceledException)
                        {
                            if (!cancellation.IsCancellationRequested) log("Request failed. " + error.Message);
                        }
                    }
                }
            }
            catch (Exception error) when (error is SocketException || error is ObjectDisposedException)
            {
                if (!cancellation.IsCancellationRequested) log("Listener stopped. " + error.Message);
            }
        }

        private void Reply(TcpClient client, CancellationToken cancellation)
        {
            client.ReceiveTimeout = 5000;
            client.SendTimeout = 5000;
            client.NoDelay = true;
            var stream = client.GetStream();
            var peer = client.Client.RemoteEndPoint;
            var local = (IPEndPoint)client.Client.LocalEndPoint;
            var bytes = new List<byte>();
            for (int i = 0; i < 258; i++)
            {
                int value = stream.ReadByte();
                if (value < 0) break;
                bytes.Add((byte)value);
                if (value == '\n') break;
            }
            var request = new StringBuilder();
            foreach (byte value in bytes)
                request.Append(value >= 32 && value <= 126 && value != '\\'
                    ? ((char)value).ToString() : "\\x" + value.ToString("X2", CultureInfo.InvariantCulture));
            string prefix = peer + " selector " + request;
            string selector = bytes.Count < 2 ? "" : Encoding.ASCII.GetString(bytes.ToArray(), 0, bytes.Count - 2);
            if (bytes.Count < 2 || bytes[bytes.Count - 2] != '\r' || bytes[bytes.Count - 1] != '\n' ||
                bytes.Exists(value => value >= 128) ||
                !fixture.Routes.TryGetValue(selector, out var route))
            {
                log(prefix + " → 0 response bytes");
                return;
            }

            if (!fixture.Bodies.TryGetValue(route.Body, out var body) || body.Text == null)
                throw new InvalidDataException("The fixture is missing response body " + route.Body + ".");
            var response = Encoding.ASCII.GetBytes(body.Text.Replace("{ip}", local.Address.ToString())
                .Replace("{port}", local.Port.ToString(CultureInfo.InvariantCulture)));
            if (route.FirstBytes < 0 || route.FirstBytes > response.Length)
                throw new InvalidDataException("Invalid response split.");
            var acceptedAt = DateTimeOffset.UtcNow;
            bool traceAtGet = atGetTiming && (selector == "/menu" || selector == "/next" ||
                selector == "/gap" || selector == "/after-gap");
            int initial = traceAtGet && selector == "/gap" ? 0 : route.InitialDelay;
            int hold = traceAtGet && selector == "/next" ? 750 : route.CloseDelay;
            var clock = traceAtGet || route.Gap > 0 ? Stopwatch.StartNew() : null;
            int written = 0;
            bool peerEnd = false;
            void Trace(string message)
            {
                if (clock != null)
                    log(prefix + " [" + acceptedAt.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) +
                        "Z +" + clock.ElapsedMilliseconds + " ms] " + message);
            }
            void Wait(int duration)
            {
                if (duration <= 0) return;
                if (clock == null || peerEnd)
                {
                    if (cancellation.WaitHandle.WaitOne(duration)) cancellation.ThrowIfCancellationRequested();
                    return;
                }
                long until = clock.ElapsedMilliseconds + duration;
                while (clock.ElapsedMilliseconds < until)
                {
                    long remaining = until - clock.ElapsedMilliseconds;
                    if (remaining <= 0) break;
                    if (cancellation.WaitHandle.WaitOne((int)Math.Min(25, remaining)))
                        cancellation.ThrowIfCancellationRequested();
                    if (!peerEnd && client.Client.Poll(0, SelectMode.SelectRead) && client.Client.Available == 0)
                    {
                        peerEnd = true;
                        Trace("peer socket became readable with zero bytes available");
                    }
                }
            }
            void Write(int offset, int count)
            {
                Trace("write " + count + " bytes at offset " + offset);
                stream.Write(response, offset, count);
                written += count;
                Trace("write accepted (" + written + "/" + response.Length + " bytes)");
            }

            Trace("request received, initial " + initial + " ms, split " + route.FirstBytes +
                ", gap " + route.Gap + " ms, close delay " + hold + " ms");
            try
            {
                Wait(initial);
                if (route.FirstBytes > 0)
                {
                    Write(0, route.FirstBytes);
                    Wait(route.Gap);
                }
                Write(route.FirstBytes, response.Length - route.FirstBytes);
                log(prefix + " → " + response.Length + " bytes written");
                Wait(hold);
                Trace("server closing");
            }
            catch (Exception error) when (error is SocketException || error is IOException)
            {
                if (!cancellation.IsCancellationRequested)
                    log(prefix + " → write or socket check failed after " + written + "/" + response.Length +
                        " bytes accepted. " + error.Message);
            }
        }

        public void Dispose()
        {
            try { stop.Cancel(); }
            catch (ObjectDisposedException) { }
            finally { listener.Stop(); }
        }

        [DataContract]
        private sealed class Fixture
        {
            [DataMember(Name = "schema_version")] public int Schema { get; set; }
            [DataMember(Name = "fixture_version")] public int Version { get; set; }
            [DataMember(Name = "selector_ending")] public string Ending { get; set; }
            [DataMember(Name = "routes")] public Dictionary<string, Route> Routes { get; set; }
            [DataMember(Name = "bodies")] public Dictionary<string, Body> Bodies { get; set; }
        }

        [DataContract]
        private sealed class Route
        {
            [DataMember(Name = "body")] public string Body { get; set; }
            [DataMember(Name = "first_bytes")] public int FirstBytes { get; set; }
            [DataMember(Name = "gap_ms")] public int Gap { get; set; }
            [DataMember(Name = "initial_delay_ms")] public int InitialDelay { get; set; }
            [DataMember(Name = "close_delay_ms")] public int CloseDelay { get; set; }
        }

        [DataContract]
        private sealed class Body
        {
            [DataMember(Name = "ascii")] public string Text { get; set; }
        }
    }
}
