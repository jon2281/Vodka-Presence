using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// SignalTest creates a shared buffer for this child process. All fields are synthetic.
internal static class BridgeProbe
{
    [DllImport("kernel32.dll")]
    static extern ulong GetTickCount64();

    static void WriteText(MemoryMappedViewAccessor fields, int offset, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value + "\0");
        fields.WriteArray(offset, bytes, 0, bytes.Length);
    }

    static int Main(string[] args)
    {
        if (args.Length != 1 || !args[0].StartsWith(@"Local\VodkaProbeTest-", StringComparison.Ordinal)) return 1;
        using (var ready = EventWaitHandle.OpenExisting(args[0]))
            if (!ready.WaitOne(10000)) return 2;
        int pid = Process.GetCurrentProcess().Id;
        using (var file = MemoryMappedFile.OpenExisting(@"Local\ViceAirPresence5-" + pid))
        using (var fields = file.CreateViewAccessor(0, 912))
        {
            fields.Write(0, 1); // An odd sequence number marks an incomplete snapshot.
            Thread.MemoryBarrier();
            fields.Write(4, pid);
            fields.Write(8, GetTickCount64());
            fields.Write(16, 0x35534156);
            fields.Write(20, 1); // Character
            fields.Write(24, 1); // Free roaming
            fields.Write(28, 2); // Playing
            fields.Write(32, 1); // YouTube Music
            WriteText(fields, 36, "Custom");
            WriteText(fields, 132, "Test Artist");
            WriteText(fields, 388, "Test Track");
            fields.Write(900, 0);
            fields.Write(904, 0L);
            Thread.MemoryBarrier();
            fields.Write(0, 2);
        }
        return 0;
    }
}
