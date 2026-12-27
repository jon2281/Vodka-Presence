using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Principal;
using Fields = System.Collections.Generic.Dictionary<string,object>;

// Local Discord RPC. Neither READY nor server payloads are written to disk.
internal sealed class Rpc : IDisposable
{
    // Public Discord application identifier. Never supply a client secret or a user token.
    internal static readonly string App = ApplicationId();
    static string ApplicationId() {
        string id = Environment.GetEnvironmentVariable("VODKA_PRESENCE_APP_ID") ?? "";
        return System.Text.RegularExpressions.Regex.IsMatch(id, @"\A[1-9][0-9]{16,19}\z") ? id : "1445160676522856458";
    }
    const int MaxLength = 1024 * 1024;
    readonly NamedPipeClientStream pipe;
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = MaxLength };
    readonly byte[] header = new byte[8];
    Task<int> reading;
    internal bool ImageConfirmed, BadgeConfirmed, BadgeTooltipConfirmed;
    internal static string Field(Fields fields, string name)
    {
        object value;
        return fields != null && fields.TryGetValue(name, out value) ? Convert.ToString(value) : "";
    }
    static Fields Child(Fields fields, string name)
    {
        object value;
        return fields != null && fields.TryGetValue(name, out value) ? value as Fields : null;
    }
    internal Rpc(string pipeName)
    {
        pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try {
            pipe.Connect(300);
            BeginHeader();
            Send(0, new { v = 1, client_id = App });
            WaitFor(null);
        } catch { Dispose(); throw; }
    }
    void BeginHeader() { reading = pipe.ReadAsync(header, 0, 8); }
    static void Await(Task t, Stopwatch clock)
    {
        int left = 4000 - (int)clock.ElapsedMilliseconds;
        if (left <= 0 || !t.Wait(left)) throw new TimeoutException();
    }
    void ReadExact(byte[] buffer, int count, Stopwatch clock)
    {
        while (count < buffer.Length) {
            Task<int> part = pipe.ReadAsync(buffer, count, buffer.Length - count);
            Await(part, clock);
            if (part.Result == 0) throw new EndOfStreamException();
            count += part.Result;
        }
    }
    void Send(int opcode, object message)
    {
        byte[] body = message as byte[] ?? Encoding.UTF8.GetBytes(json.Serialize(message));
        byte[] packet = new byte[8 + body.Length];
        Buffer.BlockCopy(BitConverter.GetBytes(opcode), 0, packet, 0, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(body.Length), 0, packet, 4, 4);
        Buffer.BlockCopy(body, 0, packet, 8, body.Length);
        Await(pipe.WriteAsync(packet, 0, packet.Length), Stopwatch.StartNew());
    }
    Fields Receive(Stopwatch clock)
    {
        Await(reading, clock);
        if (reading.Result == 0) throw new EndOfStreamException();
        ReadExact(header, reading.Result, clock);
        int op = BitConverter.ToInt32(header, 0), len = BitConverter.ToInt32(header, 4);
        if (len < 0 || len > MaxLength) throw new InvalidDataException();
        byte[] body = new byte[len];
        ReadExact(body, 0, clock);
        if (op == 2) throw new EndOfStreamException();
        BeginHeader();
        if (op == 3) Send(4, body);
        return op == 1 ? json.DeserializeObject(Encoding.UTF8.GetString(body)) as Fields : null;
    }
    Fields WaitFor(string nonce)
    {
        Stopwatch clock = Stopwatch.StartNew();
        while (true) {
            Fields response = Receive(clock);
            if (response == null) continue;
            string evt = Field(response, "evt");
            if (nonce != null && Field(response, "nonce") != nonce) continue;
            if (evt == "ERROR") {
                int code;
                int.TryParse(Field(Child(response, "data"), "code"), out code);
                throw new Rejected(code);
            }
            if (nonce == null ? evt == "READY" : Field(response, "cmd") == "SET_ACTIVITY")
                return Child(response, "data");
        }
    }
    internal void Poll()
    {
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 16 && reading.IsCompleted; i++) Receive(clock);
    }
    internal string Set(int pid, object activity)
    {
        string nonce = Guid.NewGuid().ToString("N");
        Send(1, new { cmd = "SET_ACTIVITY", args = new { pid = pid, activity = activity }, nonce = nonce });
        Fields data = WaitFor(nonce);
        if (activity == null) return "Activity cleared";
        Fields assets = Child(data, "assets");
        Fields sent = json.DeserializeObject(json.Serialize(activity)) as Fields;
        long sentEpoch, returnedEpoch;
        bool timed = Int64.TryParse(Field(Child(sent, "timestamps"), "start"), out sentEpoch)
            && Int64.TryParse(Field(Child(data, "timestamps"), "start"), out returnedEpoch)
            && (returnedEpoch == sentEpoch || returnedEpoch == sentEpoch * 1000);
        ImageConfirmed = Field(assets, "large_image").Length != 0;
        BadgeConfirmed = Field(assets, "small_image").Length != 0;
        BadgeTooltipConfirmed=BadgeConfirmed && Field(assets,"small_text").Length>0 &&
            Field(assets,"small_text")==Field(Child(sent,"assets"),"small_text");
        return "Discord accepted" + (Field(data, "details").Length > 0 && Field(data, "details") == Field(sent, "details") ? " details" : "") +
            (Field(data, "state").Length > 0 && Field(data, "state") == Field(sent, "state") ? " + state" : "") +
            (timed ? " + game start time" : "") +
            (ImageConfirmed ? " + artwork" : "") + (BadgeConfirmed ? " + badge" : "") +
            (Field(assets, "large_text").Length > 0 && Field(assets, "large_text") == Field(Child(sent, "assets"), "large_text") ? " + tooltip" : "");
    }
    internal sealed class Rejected : Exception
    {
        internal readonly int Code;
        internal Rejected(int code) { Code = code; }
    }
    public void Dispose() { pipe.Dispose(); }
}
