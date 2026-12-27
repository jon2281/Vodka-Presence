using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using JsonObject = System.Collections.Generic.Dictionary<string, object>;

internal static class PresencePipeTest
{
    const int Pid = 4321;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static byte[] ReadExact(Stream pipe, int count)
    {
        byte[] bytes = new byte[count];
        for (int i = 0; i < count; )
        {
            int n = pipe.Read(bytes, i, count - i);
            if (n == 0) throw new EndOfStreamException();
            i += n;
        }
        return bytes;
    }

    static string Receive(Stream pipe, int opcode)
    {
        byte[] header = ReadExact(pipe, 8);
        Require(BitConverter.ToInt32(header, 0) == opcode, "Expected opcode " + opcode);
        int size = BitConverter.ToInt32(header, 4);
        Require(size > 0 && size <= 65536, "Invalid frame length");
        return Encoding.UTF8.GetString(ReadExact(pipe, size));
    }

    static void Send(Stream pipe, int opcode, object body)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(body));
        byte[] header = new byte[8];
        BitConverter.GetBytes(opcode).CopyTo(header, 0);
        BitConverter.GetBytes(bytes.Length).CopyTo(header, 4);
        pipe.Write(header, 0, 3);
        Thread.Sleep(10);
        pipe.Write(header, 3, 5);
        pipe.Write(bytes, 0, 2);
        Thread.Sleep(10);
        pipe.Write(bytes, 2, bytes.Length - 2);
        pipe.Flush();
    }

    static void Serve(Stream pipe, bool clear)
    {
        var hello = (JsonObject)Json.DeserializeObject(Receive(pipe, 0));
        Require(Convert.ToInt32(hello["v"]) == 1 && !String.IsNullOrEmpty(hello["client_id"] as string),
                "Invalid handshake");
        Send(pipe, 1, new { cmd = "DISPATCH", evt = "READY", data = new { v = 1 } });

        string previous = null;
        for (int i = 0; i < (clear ? 2 : 1); ++i)
        {
            var request = (JsonObject)Json.DeserializeObject(Receive(pipe, 1));
            string nonce = request["nonce"] as string;
            Require((string)request["cmd"] == "SET_ACTIVITY", "Unexpected command");
            Require(!String.IsNullOrEmpty(nonce) && nonce != previous, "Missing or reused nonce");
            var args = (JsonObject)request["args"];
            Require(Convert.ToInt32(args["pid"]) == Pid, "Wrong process ID");
            object activity = args["activity"];
            if (i == 0)
            {
                var value = (JsonObject)activity;
                Require(Convert.ToInt32(value["type"]) == 0 && (string)value["details"] == "test",
                        "Unexpected activity");
            }
            else Require(activity == null, "Clear must explicitly send a null activity");

            // The client must ignore this stale reply and still handle the ping
            // before it can receive the acknowledgement for its own request.
            Send(pipe, 1, new { cmd = "SET_ACTIVITY", evt = (string)null,
                                nonce = previous ?? "stale", data = activity });
            var ping = new { probe = "echo-123" };
            Send(pipe, 3, ping);
            Require(Receive(pipe, 4) == Json.Serialize(ping), "Pong did not echo the ping");
            Send(pipe, 1, new { cmd = "SET_ACTIVITY", evt = (string)null, nonce, data = activity });
            previous = nonce;
        }
    }

    static void Session(bool clear)
    {
        string name = "presence-test-" + Guid.NewGuid().ToString("N");
        using (var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte))
        {
            Exception serverError = null;
            var server = new Thread(() =>
            {
                try
                {
                    pipe.WaitForConnection();
                    Serve(pipe, clear);
                    pipe.WaitForPipeDrain();
                }
                catch (Exception ex) { serverError = ex; }
                finally { pipe.Dispose(); }
            });
            server.IsBackground = true;
            server.Start();
            try
            {
                using (var rpc = new Rpc(name))
                {
                    var activity = new { type = 0, details = "test" };
                    rpc.Set(Pid, activity);
                    if (clear) rpc.Set(Pid, null);
                    Require(server.Join(5000), "The server did not finish its exchange");
                    if (!clear)
                    {
                        bool failed = false;
                        try { rpc.Set(Pid, activity); }
                        catch (Exception) { failed = true; }
                        Require(failed, "Set succeeded after the server disconnected");
                    }
                }
            }
            finally
            {
                if (server.Join(1000) && serverError != null)
                    throw new Exception("Fake server failed", serverError);
            }
        }
    }

    public static int Main()
    {
        Exception failure = null;
        var test = new Thread(() =>
        {
            try { Session(false); Session(true); }
            catch (Exception ex) { failure = ex; }
        });
        test.IsBackground = true;
        test.Start();
        if (!test.Join(20000)) failure = new TimeoutException("Pipe test exceeded 20 seconds");
        if (failure != null) { Console.Error.WriteLine(failure); return 1; }
        Console.WriteLine("PASS: handshake, fragmented frames, ping/pong, nonce, disconnect, reconnect, clear");
        return 0;
    }
}
