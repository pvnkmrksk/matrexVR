using UnityEngine;
using NetMQ;
using NetMQ.Sockets;
using System.Threading;
using System;
using Newtonsoft.Json;

/// <summary>Subscribes to a rig's ZeroMQ tracker endpoint on a dedicated worker thread and publishes atomic pose snapshots.</summary>
public class ZmqListener : MonoBehaviour
{
    internal static bool TransportShuttingDown { get; private set; }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ConfigureWindowsTransport()
    {
        // Tracker subscribers and the telemetry publisher share one NetMQ context.
        // Unity Mono needs the managed socket and completion port before either worker starts.
        AsyncIO.ForceDotNet.Force();
#if !UNITY_EDITOR
        TransportShuttingDown = false;
        Application.quitting -= ShutDownWindowsTransport;
        Application.quitting += ShutDownWindowsTransport;
#endif
    }
#endif

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private static void ShutDownWindowsTransport()
    {
        if (TransportShuttingDown) return;
        TransportShuttingDown = true;

        // Only a committed player quit owns the whole context. Each worker first
        // disposes its own socket, including listeners on inactive rigs.
        var trackers = FindObjectsByType<ZmqListener>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var tracker in trackers) tracker.isRunning = false;
        foreach (var telemetry in FindObjectsByType<ExperimentTelemetry>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            telemetry.Close();
        foreach (var tracker in trackers) tracker.StopListener(Timeout.Infinite);
        Debug.Log("Windows transport socket owners stopped. Closing the NetMQ context.");
        NetMQConfig.Cleanup();
        Debug.Log("Windows NetMQ context closed.");
    }
#endif

    [SerializeField]
    [Tooltip("The ip address of the socket to connect to")]
    public string address = "localhost"; // Replace with your socket address

    [Tooltip("The port of the socket to connect to")]
    [SerializeField]
    public int port = 9872; // Replace with your port number

    private Thread listenerThread;
    private volatile bool isRunning;
    private volatile bool restartPending;
    private bool started;
    private static int activeWorkerCount;
    public static int ActiveWorkerCount => Volatile.Read(ref activeWorkerCount);
    private volatile string workerState = "not started";
    private volatile string workerFailure;
    private string pendingWarning;
    private volatile string wireFormat;
    private ClosedLoopMode backend=ClosedLoopMode.Kinefly;
    public string Endpoint { get; private set; }
    public string WireFormat => wireFormat;
    public string Failure => workerFailure;
    public string State => workerState != "waiting for packets" ? workerState :
        !HasPose ? "waiting for packets" : HasFreshPose() ? "receiving" : "stale";
    // Pose is a multi-word struct. Publish/copy it under one lock so a render frame
    // cannot combine position or quaternion components from different network packets.
    private readonly object poseLock = new object();
    private Pose latestPose;
    private Vector3 latestRawRotation;
    // Preserve wire values for Bogong/Kinefly. Do not recover signed radians from a quaternion.
    public struct RawSample
    {
        public Vector3 position;
        public Vector3 rotation;
        public Quaternion convertedRotation;
        public long sequence, receivedUtcTicks;
        public bool hasPose;
        public bool ficTracRow;
        public string sourceFrame,sourceSequence,sourceTimestamp,sourceClock,sourceSessionId,receiverSessionId;
        public int sourceEpoch;
    }
    /// <summary>Atomically copies the latest decoded pose, raw wire angles, and source frame metadata.</summary>
    public RawSample ReadRawSample()
    {
        lock (poseLock) return new RawSample { position = latestPose.position, rotation = latestRawRotation, convertedRotation = latestPose.rotation,
            sequence = receivedSequence, receivedUtcTicks = lastPoseTicksUtc, hasPose = hasPose, ficTracRow=isFicTracRow,
            sourceFrame=sourceFrame,sourceSequence=sourceSequence,sourceTimestamp=sourceTimestamp,sourceClock=sourceClock,
            sourceSessionId=sourceSessionId,receiverSessionId=receiverSessionId,sourceEpoch=sourceEpoch };
    }
    private bool hasPose;
    private bool isFicTracRow;
    public Pose pose
    {
        get { lock (poseLock) return latestPose; }
        private set { lock (poseLock) latestPose = value; }
    }
    public bool HasPose
    {
        get { lock (poseLock) return hasPose; }
        private set { lock (poseLock) hasPose = value; }
    }
    public double SecondsSinceLastPose
    {
        get
        {
            lock (poseLock)
            {
                if (!hasPose || lastPoseTicksUtc == 0) return double.PositiveInfinity;
                return TimeSpan.FromTicks(DateTime.UtcNow.Ticks - lastPoseTicksUtc).TotalSeconds;
            }
        }
    }

    private long lastPoseTicksUtc, receivedSequence;
    private string sourceFrame,sourceSequence,sourceTimestamp,sourceClock,sourceSessionId,receiverSessionId;
    private int sourceEpoch;

    // Keep legacy missing-field defaults (zero) for trackers that only send yaw.
#pragma warning disable CS0649
    private class ZmqMessage
    {
        public float x;
        public float y;
        public float z;
        public float roll;
        public float pitch;
        public float yaw;
    }
#pragma warning restore CS0649

    void Start()
    {
        started = true;
        StartListener();
    }

    private void OnEnable() { if (started) StartListener(); }
    private void OnDisable() { restartPending = false; StopListener(); }

    /// <summary>Stops any active subscriber worker and restarts listening with the latest rig configuration.</summary>
    public void RestartListener()
    {
        if (TransportShuttingDown || !isActiveAndEnabled) return;
        StopListener();
        if (!started) return;
        if (listenerThread != null && listenerThread.IsAlive)
        {
            restartPending = true;
            return;
        }
        StartListener();
    }

    private void StartListener()
    {
        if (TransportShuttingDown) { restartPending = false; return; }
        // A timed-out worker is still owned here. Never overwrite it and create another socket;
        // queue a deferred restart that Update() executes as soon as the previous worker exits.
        if (listenerThread != null && listenerThread.IsAlive)
        {
            if (!isRunning)
            {
                restartPending = true;
                workerState = "stopping";
                Debug.LogWarning("Tracking listener is still stopping on " + Endpoint + "; queued restart once socket closes.");
            }
            return;
        }
        restartPending = false;
        listenerThread = null;
        wireFormat = null;
        ApplySystemConfig();
        workerFailure = null;
        lock(poseLock) {receiverSessionId=Guid.NewGuid().ToString("N");sourceEpoch=0;sourceFrame=sourceSequence=sourceTimestamp=sourceClock=sourceSessionId=null;hasPose=false;}
        if (MainController.Instance?.InputKind == "demonstration")
        {
            Endpoint = null;
            workerState = "demo input";
            return;
        }
        string endpoint = $"tcp://{address}:{port}";
        Endpoint = endpoint;
        workerState = "starting";
        isRunning = true;
        ClosedLoopMode interpretation=backend;
        listenerThread = new Thread(() => Listen(endpoint,interpretation)) { IsBackground = true, Name = name + "_ZmqListener" };
        listenerThread.Start();
    }

    private void Listen(string endpoint,ClosedLoopMode interpretation)
    {
        Interlocked.Increment(ref activeWorkerCount);
        // Create, use and dispose on one thread. Main-thread shutdown only sets a flag.
        try
        {
            using (var socket = new SubscriberSocket())
            {
                socket.Options.Linger = TimeSpan.Zero;
                socket.Connect(endpoint);
                socket.SubscribeToAnyTopic();
                workerState = "waiting for packets";
                while (isRunning)
                {
                    NetMQMessage frames = new NetMQMessage();
                    if (!socket.TryReceiveMultipartMessage(TimeSpan.FromMilliseconds(100), ref frames)) continue;
                    if (!isRunning) break;
                    try
                    {
                        string json;
                        string format;
                        if (frames.FrameCount == 1)
                        {
                            json = frames[0].ConvertToString().TrimStart();
                            // Kinefly's ROS bridge sends a single JSON frame, with no topic.
                            // Older publishers may send the topic as a separate message.
                            // Do not discard alternate JSON samples as the old paired reads did.
                            if (!TrackerWireDecoder.IsPayload(json)) continue;
                            format = "single frame";
                        }
                        else if (frames.FrameCount == 2)
                        {
                            json = frames[1].ConvertToString();
                            format = "topic + JSON";
                        }
                        else throw new FormatException("Expected a JSON pose frame or topic + JSON pose frames.");
                        var decoded=TrackerWireDecoder.Decode(json,interpretation);
                        lock(poseLock)
                        {
                            if(ulong.TryParse(sourceFrame,out ulong previousFrame)&&ulong.TryParse(decoded.sourceFrame,out ulong nextFrame)&&nextFrame<previousFrame)sourceEpoch++;
                            sourceFrame=decoded.sourceFrame;sourceSequence=decoded.sourceSequence;sourceTimestamp=decoded.sourceTimestamp;sourceClock=decoded.sourceClock;sourceSessionId=decoded.sourceSessionId;
                            latestRawRotation=decoded.rotation;latestPose=new Pose(decoded.position,decoded.orientation);
                            isFicTracRow=decoded.ficTracRow;hasPose=true;lastPoseTicksUtc=DateTime.UtcNow.Ticks;receivedSequence++;
                        }
                        format=decoded.format=="JSON pose"?(frames.FrameCount==1?"single JSON":"topic + JSON"):decoded.format;
                        if (wireFormat == null) Debug.Log("Tracking input received on " + endpoint + " (" + format + ").");
                        wireFormat = format;
                    }
                    catch (Exception ex)
                    {
                        // Limit repeated malformed-packet reports to once per second.
                        long now = DateTime.UtcNow.Ticks;
                        if (now - lastPacketErrorTicks >= TimeSpan.TicksPerSecond)
                        {
                            lastPacketErrorTicks = now;
                            Debug.LogError("Invalid tracking packet on " + endpoint + ": " + ex.Message);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            if (isRunning)
            {
                workerFailure = ex.Message;
                workerState = "error";
                // Transport failure is optional input availability, not a VR
                // startup failure. Publish to the main thread so run warnings
                // and their archived trace retain the actual endpoint/cause.
                Interlocked.Exchange(ref pendingWarning, "Tracking input unavailable on " + endpoint +
                    "; VR continues with manual/autopilot controls. " + ex.Message);
            }
        }
        finally
        {
            Interlocked.Decrement(ref activeWorkerCount);
            if (workerState != "error") workerState = "stopped";
        }
    }
    private void Update()
    {
        if (restartPending && isActiveAndEnabled && !TransportShuttingDown && (listenerThread == null || !listenerThread.IsAlive))
        {
            listenerThread = null;
            StartListener();
        }
        string warning = Interlocked.Exchange(ref pendingWarning, null);
        if (warning == null) return;
        if (MainController.Instance != null) MainController.Instance.AddRecordingWarning(warning);
        else Debug.LogWarning(warning);
    }
    private long lastPacketErrorTicks;

    private void ApplySystemConfig()
    {
        // Find the MainController
        MainController mainController = MainController.Instance != null ? MainController.Instance : FindFirstObjectByType<MainController>();
        if (mainController != null)
        {
            // Get config values based on GameObject name
            if (!mainController.TryGetSystemConfigForGameObject(gameObject, out SystemConfig config))
            {
                Debug.LogError($"No tracking config found for {gameObject.name}; retaining component endpoint tcp://{address}:{port}. Check vrId in system_config.json.");
                return;
            }

            // Apply config values directly
            address = config.zmqAddress;
            port = config.zmqPort;
            backend = config.closedLoopMode;

            Debug.Log($"Applied system config to {gameObject.name}: ZMQ={address}:{port}");
        }
    }

    void OnDestroy()
    {
        StopListener();
    }

    private void UpdatePose(ZmqMessage zmqMessage)
    {
        if (zmqMessage == null || !Finite(zmqMessage.x) || !Finite(zmqMessage.y) || !Finite(zmqMessage.z) ||
            !Finite(zmqMessage.pitch) || !Finite(zmqMessage.yaw) || !Finite(zmqMessage.roll))
            throw new FormatException("Tracking pose must contain finite numbers.");
        // Transform the position
        Vector3 position = new Vector3(zmqMessage.x, zmqMessage.y, zmqMessage.z);

        // Transform the rotation
        Quaternion rotation = Quaternion.Euler(zmqMessage.pitch, zmqMessage.yaw, zmqMessage.roll);

        // Update the pose
        lock (poseLock)
        {
            latestRawRotation = new Vector3(zmqMessage.pitch, zmqMessage.yaw, zmqMessage.roll);
            latestPose = new Pose(position, rotation);
            isFicTracRow = false;
            hasPose = true;
            lastPoseTicksUtc = DateTime.UtcNow.Ticks;
            receivedSequence++;
        }
    }

    private void PublishPose(Pose value)
    {
        Vector3 euler = value.rotation.eulerAngles;
        lock (poseLock)
        {
            latestRawRotation = euler;
            latestPose = value;
            isFicTracRow = false;
            hasPose = true;
            lastPoseTicksUtc = DateTime.UtcNow.Ticks;
            receivedSequence++;
        }
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    public bool HasFreshPose(double maxAgeSeconds = 1.0)
    {
        return HasPose && SecondsSinceLastPose <= maxAgeSeconds;
    }

    private void StopListener(int timeoutMilliseconds = 500)
    {
        isRunning = false;

        if (listenerThread != null && listenerThread.IsAlive)
        {
            if (!listenerThread.Join(timeoutMilliseconds))
            {
                Debugger.Log($"ZMQ listener thread for {gameObject.name} did not stop within {timeoutMilliseconds} ms.", 2);
            }
        }

        if (listenerThread == null || !listenerThread.IsAlive)
        {
            listenerThread = null;
            workerState = "stopped";
        }
        else workerState = "stopping";
    }
}
