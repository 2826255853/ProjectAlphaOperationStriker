#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Temporary play-through probe for the first air raid of the Thunder Foundry. Plays the
/// saved scene through its normal flow, fast-forwards the ground waves (killing ground
/// enemies, keeping the player alive), then observes the first flying wave at normal speed:
/// records per-frame trajectories, speeds, headings, rally leg transitions and captures
/// player-POV plus overview screenshots. Observation only - it never changes game code or
/// scene data, and it is removed from Assets right after the run.
/// </summary>
public static class FlyingLanePlayProbe
{
    public const string ScenePath = "Assets/Scenes/DOUBLE_LAYER_FACILITY.unity";
    public static string OutputDir = @"C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\first-air-wave-playthrough";

    static FlyingLanePlayProbe()
    {
        EditorApplication.update -= WatchdogTick;
        EditorApplication.update += WatchdogTick;
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutputDir);
        File.WriteAllText(Path.Combine(OutputDir, "probe-start.marker"), DateTime.UtcNow.ToString("O"));
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>
    /// Attached in play mode right after the scene loads. The editor playModeStateChanged
    /// path proved unreliable under batch mode, so the driver mounts itself via the runtime
    /// initialization hook instead; the marker file gates it to probe runs only.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void MountDriverIfRequested()
    {
        string marker = Path.Combine(OutputDir, "probe-start.marker");
        if (!File.Exists(marker)) return;
        if (UnityEngine.Object.FindFirstObjectByType<FlyingLaneProbeDriver>() != null) return;
        var host = new GameObject("FlyingLaneProbeDriver");
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<FlyingLaneProbeDriver>();
        Debug.Log("PROBE: driver host created via runtime init hook");
    }

    /// <summary>Hard abort when a run outlives every legitimate phase budget.</summary>
    private static void WatchdogTick()
    {
        if (!EditorApplication.isPlaying) return;
        foreach (string name in new[] { "probe-start.marker", "probe-active.marker" })
        {
            string marker = Path.Combine(OutputDir, name);
            if (!File.Exists(marker)) continue;
            if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(marker)).TotalSeconds > 600)
            {
                Debug.LogError($"PROBE_WATCHDOG: {name} exceeded 600 s of play time, aborting.");
                EditorApplication.Exit(4);
            }
            break;
        }
    }
}

public sealed class FlyingLaneProbeDriver : MonoBehaviour
{
    private enum Phase { FastForward, Record, Done }

    private sealed class Track
    {
        public int id;
        public string name;
        public string side;
        public MonsterPathFollower follower;
        public Vector3 lastPos;
        public float lastHeading;
        public float lastSpeed;
        public float lastSampleTime = -1f;
        public int lastRallyIndex = int.MinValue;
        public bool ended;
        public string endReason;
        public float spawnTime;
        public float maxSpeed, minSpeed = float.MaxValue;
        public float maxSpeedJump;
        public float maxYawRate;
        public int yawFlips;
        public float lastYawRate;
        public float maxY = float.MinValue, minY = float.MaxValue;
        public readonly List<string> events = new List<string>();
        public readonly List<float[]> samples = new List<float[]>(); // t, x, y, z, speed
    }

    private Phase phase = Phase.FastForward;
    private float fastForwardStartReal;
    private float killTimer;
    private float healTimer;
    private float heartbeatTimer;
    private float recordStartGame;
    private float lastShotTime = -10f;
    private float lastFlightSeenTime;
    private float lastRealTime;
    private int shotIndex;
    private bool anyFlightSeen;
    private Camera overviewCamera;
    private readonly List<Track> tracks = new List<Track>();
    private readonly StringBuilder csv = new StringBuilder("time,track,side,name,x,y,z,speed,headingDeg,yawRateDegS,rallyIndex,remainingM\n");

    private void Start()
    {
        try { File.Delete(Path.Combine(FlyingLanePlayProbe.OutputDir, "probe-start.marker")); } catch { /* best effort */ }
        File.WriteAllText(Path.Combine(FlyingLanePlayProbe.OutputDir, "probe-active.marker"), DateTime.UtcNow.ToString("O"));
        fastForwardStartReal = Time.realtimeSinceStartup;
        lastRealTime = fastForwardStartReal;
        Time.timeScale = 8f;
        var go = new GameObject("ProbeOverviewCamera");
        overviewCamera = go.AddComponent<Camera>();
        overviewCamera.fieldOfView = 70f;
        overviewCamera.nearClipPlane = 0.5f;
        Debug.Log("PROBE: fast-forward phase, timeScale=8");
    }

    private void Update()
    {
        float now = Time.realtimeSinceStartup;
        float realDt = now - lastRealTime;
        lastRealTime = now;
        MonsterPathFollower[] flying = FindObjectsByType<MonsterPathFollower>(FindObjectsSortMode.None)
            .Where(f => f.enabled && f.gameObject.activeInHierarchy && f.IsFlying)
            .ToArray();

        heartbeatTimer -= realDt;
        if (heartbeatTimer <= 0f)
        {
            heartbeatTimer = 10f;
            Debug.Log($"PROBE: heartbeat phase={phase} game_t={Time.time:F1} timeScale={Time.timeScale} flying={flying.Length} tracks={tracks.Count}");
        }

        switch (phase)
        {
            case Phase.FastForward:
            {
                if (flying.Length > 0)
                {
                    Debug.Log($"PROBE: {flying.Length} flying monster(s) detected at game time {Time.time:F2} -> record phase, timeScale=1");
                    Time.timeScale = 1f;
                    recordStartGame = Time.time;
                    phase = Phase.Record;
                }
                else
                {
                    Time.timeScale = 8f;
                    killTimer -= realDt;
                    if (killTimer <= 0f)
                    {
                        killTimer = 0.25f;
                        foreach (var health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                            if (!health.IsDead) health.TakeDamage(99999f);
                    }
                    healTimer -= realDt;
                    if (healTimer <= 0f)
                    {
                        healTimer = 1f;
                        PlayerHealth player = PlayerHealth.Instance;
                        if (player != null && !player.IsDead && player.CurrentHealth < player.MaxHealth * 0.6f)
                        {
                            player.ResetHealth();
                            Debug.Log($"PROBE: player healed to full at game time {Time.time:F2}");
                        }
                    }
                    if (now - fastForwardStartReal > 420f)
                    {
                        Debug.LogError("PROBE_TIMEOUT: the first air wave did not start within 420 s of real time.");
                        Finish(true);
                    }
                }
                break;
            }
            case Phase.Record:
            {
                KeepPlayerAlive();
                Sample(flying);
                bool anyAlive = flying.Any(f => !f.HasArrived && !(f.GetComponent<EnemyHealth>()?.IsDead ?? false));
                if (anyAlive) lastFlightSeenTime = Time.time;
                if (anyFlightSeen && Time.time - Mathf.Max(lastFlightSeenTime, recordStartGame) > 4f)
                {
                    Debug.Log("PROBE: every flight ended, finishing run.");
                    Finish(false);
                    break;
                }
                if (Time.time - recordStartGame > 150f)
                {
                    Debug.Log("PROBE: record phase hit the 150 s cap.");
                    Finish(false);
                    break;
                }
                if (Time.time - lastShotTime >= 1.5f)
                {
                    lastShotTime = Time.time;
                    UpdateOverview(flying);
                    Capture(shotIndex++);
                }
                break;
            }
        }
    }

    private void KeepPlayerAlive()
    {
        PlayerHealth player = PlayerHealth.Instance;
        if (player != null && !player.IsDead && player.CurrentHealth < player.MaxHealth * 0.6f)
        {
            player.ResetHealth();
            Debug.Log($"PROBE: player healed to full at game time {Time.time:F2}");
        }
    }

    private static float Heading(Transform transform)
    {
        Vector3 forward = transform.forward;
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }

    private void Sample(MonsterPathFollower[] flying)
    {
        float t = Time.time;
        foreach (var f in flying)
        {
            Track track = tracks.FirstOrDefault(candidate => candidate.follower == f);
            if (track == null)
            {
                track = new Track
                {
                    id = tracks.Count,
                    name = f.gameObject.name,
                    side = f.transform.position.x < 0f ? "L" : "R",
                    follower = f,
                    spawnTime = t,
                    lastPos = f.transform.position,
                    lastHeading = Heading(f.transform)
                };
                track.events.Add($"{t:F2} spawn {track.side} @ {f.transform.position:F1}");
                tracks.Add(track);
                anyFlightSeen = true;
            }

            if (!track.ended && (f.HasArrived || f.GetComponent<EnemyHealth>()?.IsDead == true))
            {
                track.ended = true;
                track.endReason = f.HasArrived ? "arrived" : "destroyed";
                track.events.Add($"{t:F2} {track.endReason} @ {f.transform.position:F1}");
            }

            Vector3 pos = f.transform.position;
            float dt = t - track.lastSampleTime;
            if (dt <= 0.0005f) continue;
            float speed = Vector3.Distance(pos, track.lastPos) / dt;
            float heading = Heading(f.transform);
            float yawRate = Mathf.DeltaAngle(track.lastHeading, heading) / dt;
            if (track.lastSpeed > 0f)
            {
                float jump = Mathf.Abs(speed - track.lastSpeed);
                if (jump > track.maxSpeedJump)
                {
                    track.maxSpeedJump = jump;
                    if (jump > 1f) track.events.Add($"{t:F2} SPEED JUMP {track.lastSpeed:F2}->{speed:F2} m/s");
                }
            }
            if (speed > track.maxSpeed) track.maxSpeed = speed;
            if (speed < track.minSpeed) track.minSpeed = speed;
            if (Mathf.Abs(yawRate) > track.maxYawRate) track.maxYawRate = Mathf.Abs(yawRate);
            if (track.lastYawRate * yawRate < 0f && Mathf.Abs(yawRate) > 5f && Mathf.Abs(track.lastYawRate) > 5f)
                track.yawFlips++;
            track.lastYawRate = yawRate;
            if (pos.y > track.maxY) track.maxY = pos.y;
            if (pos.y < track.minY) track.minY = pos.y;
            int rally = f.CurrentRallyPointIndex;
            if (rally != track.lastRallyIndex)
            {
                track.events.Add($"{t:F2} rally {track.lastRallyIndex} -> {rally} @ {pos:F1}");
                track.lastRallyIndex = rally;
            }
            csv.Append($"{t:F3},{track.id},{track.side},{track.name},{pos.x:F2},{pos.y:F2},{pos.z:F2}," +
                $"{speed:F2},{heading:F1},{yawRate:F1},{rally},{f.RemainingPathDistance:F1}\n");
            track.samples.Add(new[] { t, pos.x, pos.y, pos.z, speed });
            track.lastPos = pos;
            track.lastHeading = heading;
            track.lastSpeed = speed;
            track.lastSampleTime = t;
        }
    }

    private void UpdateOverview(MonsterPathFollower[] flying)
    {
        if (overviewCamera == null || flying.Length == 0) return;
        Vector3 centroid = Vector3.zero;
        int count = 0;
        foreach (var f in flying)
        {
            centroid += f.transform.position;
            count++;
        }
        centroid /= count;
        overviewCamera.transform.position = centroid + new Vector3(0f, 22f, -34f);
        overviewCamera.transform.rotation = Quaternion.LookRotation(centroid - overviewCamera.transform.position);
    }

    private void Capture(int index)
    {
        Camera pov = Camera.main;
        if (pov == null)
            pov = FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.isActiveAndEnabled);
        if (pov != null && pov != overviewCamera) CaptureCam(pov, $"pov_{index:D3}");
        if (overviewCamera != null) CaptureCam(overviewCamera, $"overview_{index:D3}");
    }

    private static void CaptureCam(Camera cam, string baseName)
    {
        const int width = 960;
        const int height = 540;
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previousActive = RenderTexture.active;
        Texture2D tex = null;
        try
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(FlyingLanePlayProbe.OutputDir, baseName + ".png"), tex.EncodeToPNG());
        }
        catch (Exception error)
        {
            Debug.LogWarning($"PROBE: capture {baseName} failed: {error.Message}");
        }
        finally
        {
            cam.targetTexture = null;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(rt);
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
        }
    }

    private void Finish(bool timedOut)
    {
        if (phase == Phase.Done) return;
        phase = Phase.Done;
        Time.timeScale = 1f;
        try
        {
            File.Delete(Path.Combine(FlyingLanePlayProbe.OutputDir, "probe-active.marker"));
            File.Delete(Path.Combine(FlyingLanePlayProbe.OutputDir, "probe-start.marker"));
        }
        catch { /* best effort */ }

        File.WriteAllText(Path.Combine(FlyingLanePlayProbe.OutputDir, "trajectory.csv"), csv.ToString());

        var summary = new StringBuilder();
        summary.AppendLine($"result={(timedOut ? "TIMEOUT" : "OK")} tracks={tracks.Count} game_time={Time.time:F1}");
        foreach (var track in tracks)
        {
            float duration = track.samples.Count > 0 ? track.samples[^1][0] - track.spawnTime : 0f;
            float pathLength = 0f;
            for (int i = 1; i < track.samples.Count; i++)
            {
                Vector3 a = new Vector3(track.samples[i - 1][1], track.samples[i - 1][2], track.samples[i - 1][3]);
                Vector3 b = new Vector3(track.samples[i][1], track.samples[i][2], track.samples[i][3]);
                pathLength += Vector3.Distance(a, b);
            }
            float avgSpeed = duration > 0f ? pathLength / duration : 0f;
            summary.AppendLine($"--- track {track.id} [{track.side}] {track.name}");
            summary.AppendLine($"spawn={track.spawnTime:F2}s duration={duration:F1}s path={pathLength:F0}m avg_speed={avgSpeed:F2} " +
                $"speed_min={track.minSpeed:F2} speed_max={track.maxSpeed:F2} max_jump={track.maxSpeedJump:F2} " +
                $"max_yaw_rate={track.maxYawRate:F0}deg/s yaw_flips={track.yawFlips} y_range=[{track.minY:F2},{track.maxY:F2}] " +
                $"ended={track.endReason ?? "alive"}");
            // Route discipline before the factory front: the drone must stay on its lane side.
            float factoryCrossTime = -1f, axisJoinTime = -1f;
            bool disciplineOk = true;
            foreach (var sample in track.samples)
            {
                float t = sample[0], x = sample[1], z = sample[3];
                if (factoryCrossTime < 0f && z > -29.5f) factoryCrossTime = t;
                if (axisJoinTime < 0f && z >= -18.1f) axisJoinTime = t;
                if (factoryCrossTime < 0f)
                {
                    if (track.side == "L" && x > -23.5f && z < -60f) { disciplineOk = false; track.events.Add($"{t:F2} LANE VIOLATION early cut x={x:F1} z={z:F1}"); }
                    if (track.side == "R" && x < 23.5f && z < -60f) { disciplineOk = false; track.events.Add($"{t:F2} LANE VIOLATION early cut x={x:F1} z={z:F1}"); }
                }
            }
            summary.AppendLine($"factory_cross={(factoryCrossTime >= 0f ? factoryCrossTime - track.spawnTime : -1):F1}s after spawn, " +
                $"axis_join={(axisJoinTime >= 0f ? axisJoinTime - track.spawnTime : -1):F1}s after spawn, lane_discipline={(disciplineOk ? "OK" : "VIOLATED")}");
            foreach (string line in track.events) summary.AppendLine("  " + line);
        }
        // Pairwise spacing between concurrent flights.
        float minPairDistance = float.MaxValue, pairDistanceSum = 0f;
        int pairSamples = 0;
        for (int i = 0; i < tracks.Count; i++)
        for (int j = i + 1; j < tracks.Count; j++)
        {
            foreach (var a in tracks[i].samples)
            {
                float[] nearest = null;
                float nearestDelta = float.MaxValue;
                foreach (var b in tracks[j].samples)
                {
                    float delta = Mathf.Abs(b[0] - a[0]);
                    if (delta < nearestDelta) { nearestDelta = delta; nearest = b; }
                }
                if (nearest == null || nearestDelta > 0.2f) continue;
                Vector3 pa = new Vector3(a[1], a[2], a[3]);
                Vector3 pb = new Vector3(nearest[1], nearest[2], nearest[3]);
                float distance = Vector3.Distance(pa, pb);
                if (distance < minPairDistance) minPairDistance = distance;
                pairDistanceSum += distance;
                pairSamples++;
            }
        }
        summary.AppendLine($"pair_spacing min={minPairDistance:F1}m mean={(pairSamples > 0 ? pairDistanceSum / pairSamples : 0f):F1}m over {pairSamples} paired samples");

        File.WriteAllText(Path.Combine(FlyingLanePlayProbe.OutputDir, "summary.txt"), summary.ToString());
        Debug.Log("PROBE_SUMMARY_START\n" + summary + "PROBE_SUMMARY_END");
        Debug.Log(timedOut ? "PROBE_RESULT: TIMEOUT" : "PROBE_RESULT: OK");
        EditorApplication.Exit(timedOut ? 3 : 0);
    }
}
#endif
