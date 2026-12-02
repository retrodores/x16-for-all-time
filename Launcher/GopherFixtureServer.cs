using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CommanderX16
{
    internal sealed class GopherFixtureServer : IDisposable
    {
        private readonly TcpListener listener;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Fixture fixture;
        private readonly Action<string> log;
        internal IPEndPoint Endpoint => (IPEndPoint)listener.LocalEndpoint;
        internal int Version => fixture.Version;

        internal GopherFixtureServer(string manifest, IPAddress address, int port, Action<string> log)
        {
            this.log = log;
            using (var stream = File.OpenRead(manifest))
                fixture = (Fixture)new DataContractJsonSerializer(typeof(Fixture),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(stream);
            if (fixture.Schema != 1 || fixture.Version != 1 || fixture.Ending != "\r\n" ||
                fixture.Routes == null || fixture.Bodies == null)
                throw new InvalidDataException("Unsupported Gopher fixture. Choose a fixture v1 kit.");
            listener = new TcpListener(address, port);
            listener.Start(8);
            var cancellation = stop.Token;
            _ = Task.Run(() => Serve(cancellation));
        }

        private async Task Serve(CancellationToken cancellation)
        {
            try
            {
                while (!cancellation.IsCancellationRequested)
                {
                    using (var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                    using (cancellation.Register(client.Close))
                    {
                        try { await Reply(client, cancellation).ConfigureAwait(false); }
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

        private async Task Reply(TcpClient client, CancellationToken cancellation)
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
            if (bytes.Count < 2 || bytes[bytes.Count - 2] != '\r' || bytes[bytes.Count - 1] != '\n' ||
                bytes.Exists(value => value >= 128) ||
                !fixture.Routes.TryGetValue(Encoding.ASCII.GetString(bytes.ToArray(), 0, bytes.Count - 2), out var route))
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
            if (route.InitialDelay > 0) await Task.Delay(route.InitialDelay, cancellation).ConfigureAwait(false);
            if (route.FirstBytes > 0)
            {
                stream.Write(response, 0, route.FirstBytes);
                await Task.Delay(route.Gap, cancellation).ConfigureAwait(false);
            }
            stream.Write(response, route.FirstBytes, response.Length - route.FirstBytes);
            log(prefix + " → " + response.Length + " bytes written");
            if (route.CloseDelay > 0) await Task.Delay(route.CloseDelay, cancellation).ConfigureAwait(false);
        }

        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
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
