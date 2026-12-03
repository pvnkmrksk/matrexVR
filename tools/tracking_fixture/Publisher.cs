using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using AsyncIO;
using NetMQ;
using NetMQ.Sockets;

// Explicit synthetic input for native stress tests, never installed in the app.
public static class Publisher
{
    private static int stopping;
    private static int paused;
    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    public static int Main(string[] args)
    {
        if (args.Length < 3 || args.Length > 5) return 2;
        string motion = args.Length >= 4 ? args[3] : "yaw";
        if (motion != "yaw" && motion != "orbit") return 2;
        string output = Path.GetFullPath(args[0]); int rigs = int.Parse(args[1]), rate = int.Parse(args[2]);
        int basePort = args.Length == 5 ? int.Parse(args[4]) : 30000;
        if (basePort < 1024 || basePort + rigs > 65535) return 2;
        Directory.CreateDirectory(output);
        var sockets = new List<PublisherSocket>(); var clock = Stopwatch.StartNew();
        long frames = 0, lastSlot = -1, skipped = 0; string session = "synthetic-"+motion+"-" + Process.GetCurrentProcess().Id;
        double epoch = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        try
        {
            ForceDotNet.Force();
            for (int i = 1; i <= rigs; i++)
            {
                var socket = new PublisherSocket(); sockets.Add(socket);
                socket.Options.Linger = TimeSpan.Zero; socket.Options.SendHighWatermark = 4;
                socket.Bind("tcp://127.0.0.1:" + (basePort + i));
            }
            File.WriteAllText(Path.Combine(output, "ready.json"), "{\"ready\":true,\"pid\":" + Process.GetCurrentProcess().Id +
                ",\"rigs\":" + rigs + ",\"targetHzPerRig\":" + rate + ",\"sessionId\":\"" + session + "\"}");
            new Thread(() => { string command;while((command=Console.ReadLine())!=null){if(command=="pause"){Interlocked.Exchange(ref paused,1);continue;}if(command=="resume"){Interlocked.Exchange(ref paused,0);continue;}break;}Interlocked.Exchange(ref stopping,1); }) { IsBackground = true }.Start();
            clock.Restart();
            while (Volatile.Read(ref stopping) == 0)
            {
                if(Volatile.Read(ref paused)!=0){lastSlot=-1;Thread.Sleep(10);continue;}
                long slot = (long)(clock.Elapsed.TotalSeconds * rate);
                if (slot == lastSlot) { Thread.Sleep(1); continue; }
                if (lastSlot >= 0) skipped += Math.Max(0, slot - lastSlot - 1);
                lastSlot = slot; double t = slot / (double)rate;
                for (int i = 0; i < sockets.Count; i++)
                {
                    double phase = i * 2 * Math.PI / rigs;
                    // Existing ReKKe JSON yaw is a rate in radians/second.
                    double yaw = .015 + .04 * Math.Sin(t * 2 * Math.PI / 8 + phase);
                    // Absolute cumulative walking coordinates, not direct Unity
                    // transform writes. The configured sphere radius converts
                    // the 10s circular path into ~0.82world-units/s at gain1.
                    double x = motion == "orbit" ? Math.Sin(t*2*Math.PI/10+phase) : 0;
                    double y = motion == "orbit" ? Math.Cos(t*2*Math.PI/10+phase) : 0;
                    string json = "{\"x\":"+Number(x)+",\"y\":"+Number(y)+",\"z\":0,\"roll\":0,\"pitch\":0,\"yaw\":" + Number(yaw) +
                        ",\"frame_number\":" + slot + ",\"timestamp_unix\":" + Number(epoch + t) + ",\"session_id\":\"" + session + "\"}";
                    sockets[i].SendFrame(json);
                }
                frames++;
            }
            File.WriteAllText(Path.Combine(output, "results.json"), "{\"passed\":true,\"synthetic\":true,\"rigs\":" + rigs +
                ",\"targetHzPerRig\":" + rate + ",\"framesPerRig\":" + frames + ",\"messagesSent\":" + (frames * rigs) +
                ",\"skippedPublisherSlots\":" + skipped + ",\"seconds\":" + Number(clock.Elapsed.TotalSeconds) +
                ",\"processCpuMilliseconds\":" + Number(Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds) +
                ",\"motion\":\""+motion+"\""+
                ",\"scope\":\"Actual16-socket NetMQ PUB; deterministic independent rig phases, supported ReKKe JSON fields, no camera claim. Publisher CPU is part of the workload.\"}");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { foreach (var socket in sockets) socket.Dispose(); NetMQConfig.Cleanup(true); }
    }
}
