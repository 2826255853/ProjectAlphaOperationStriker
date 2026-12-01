using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Batch entry. Stage under Assets/Editor for this run only, then remove it and its meta.
[InitializeOnLoad]
public static class FacilityRoadCombatProbe
{
    const string Run = "FacilityRoadCombatProbe.Active";
    static IEnumerator steps;
    static FacilityRoadCombatProbe() { EditorApplication.update += Tick; }
    public static void Start()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DOUBLE_LAYER_FACILITY.unity");
        SessionState.SetBool(Run, true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if (!SessionState.GetBool(Run,false) || !EditorApplication.isPlaying || Time.frameCount < 3) return;
        try
        {
            steps ??= Cases();
            if (steps.MoveNext()) return;
            Debug.Log("FACILITY_ROAD_COMBAT_PASS");
            SessionState.SetBool(Run,false);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            SessionState.SetBool(Run,false);
            EditorApplication.Exit(1);
        }
    }
    static void Check(bool ok,string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }
    static IEnumerator Cases()
    {
        Object.FindAnyObjectByType<GameStartMenu>()?.BeginOrResume();
        Time.timeScale = 4f;
        var spawns = Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None);
        foreach (var s in spawns) s.SpawningEnabled = false;
        var sentry = Resources.Load<TrapDefinition>("AutoSentryTurret");
        var roads = Object.FindObjectsByType<TrapPlacementGrid>(FindObjectsSortMode.None)
            .Where(g => g.IsInterceptionRoad).ToArray();
        var controller = Object.FindAnyObjectByType<TrapPlacementController>();
        controller.SelectedTrap = sentry;
        var priv = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(TrapPlacementController).GetMethod("RefreshGrids", priv).Invoke(controller,null);
        var resolve = typeof(TrapPlacementController).GetMethod("ResolveGridForRay", priv);
        var ground = spawns.Where(s => !s.IsFlyingEntrance).OrderBy(s => s.name).ToList();
        var middle = ground.Single(s => s.GetComponent<MapForgeObjectProperties>().objectId == "enemy-spawn-middle");
        // Seven single intercepts, a transverse row, active removal, and a walkable plate.
        for (int index = 0; index < 11; index++)
        {
            var spawn = index < 7 ? ground[index] : middle;
            string id = spawn.GetComponent<MapForgeObjectProperties>().objectId;
            var start = spawn.transform.position;
            var branch = spawn.GetComponent<AuthoredMonsterRoute>().Routes[0].points;
            Vector3 forward = (branch[1].position - start).normalized;
            bool rear = id.Contains("upper");
            Vector3 site = start + forward * (rear ? 5 : 12);
            if (index == 7) site.x -= 1f;
            var grid = roads.Single(g => Mathf.Abs(g.PlacementHeight - start.y) < .1f);
            var def = index == 9 ? AssetDatabase.LoadAssetAtPath<TrapDefinition>(GroundSpikeTrapAuthoring.DefinitionPath)
                : index == 10 ? Resources.Load<TrapDefinition>("Betty7") : sentry;
            controller.SelectedTrap = def;
            grid.TryWorldToCell(start, out var spawnCell);
            Check(!grid.CanPlaceTrap(spawnCell,def,out _),"spawn clearance " + id);
            object[] args = {new Ray(site + Vector3.up * 2,Vector3.down), Vector2Int.zero};
            Check(resolve.Invoke(controller,args) as TrapPlacementGrid == grid, "preview grid " + id);
            var origin = (Vector2Int)args[1];
            if (index == 0)
            {
                grid.TryWorldToCell(new Vector3(-96,-1,-5), out var toe);
                Check(!grid.CanPlaceTrap(toe,def,out _), "footprint crosses ramp toe");
                Vector3 original = grid.transform.position;
                try
                {
                    grid.transform.position = original + Vector3.up * .4f;
                    Check(!grid.CanPlaceTrap(origin,def,out _), "unsupported footprint");
                }
                finally { grid.transform.position = original; }
            }
            var enemy = spawn.SpawnEnemy();
            var health = enemy.GetComponent<EnemyHealth>();
            var durability = new SerializedObject(health);
            durability.FindProperty("maxHealth").floatValue = 1000000;
            durability.ApplyModifiedPropertiesWithoutUndo();
            health.ResetHealth();
            var combat = enemy.GetComponent<GroundEnemyCombat>();
            var follower = enemy.PathFollower;
            Check(combat != null && follower.IsInitialized,"spawn " + id);
            float deadline = Time.realtimeSinceStartup + 15;
            while (Vector3.Dot(enemy.transform.position-start,forward) < .5f)
            {
                Check(Time.realtimeSinceStartup < deadline, "empty route " + id);
                yield return null;
            }
            Check(grid.TryPlaceTrap(origin,def,out var trap,out var failure), id + " placement " + failure);
            grid.GetPlacementPose(origin,def,out var position,out var rotation);
            Check(Vector3.Distance(position,trap.transform.position)<.05f &&
                Quaternion.Angle(rotation,trap.transform.rotation)<.1f, "pose " + id);
            Check(!grid.CanPlaceTrap(origin,def,out _),"duplicate " + id);
            var row = new List<TrapInstance> { trap };
            if(index == 7)
            {
                foreach(int offset in new[]{-4,-2,2,4,6})
                {
                    Check(grid.TryPlaceTrap(origin + Vector2Int.right * offset,def,out var side,out failure),"row " + failure);
                    row.Add(side);
                }
            }
            foreach(var t in row)
            {
                // Isolate the enemy's attack and allow it to survive a full demolition.
                foreach(var gun in t.GetComponentsInChildren<AutoSentryTurret>()) gun.enabled = false;
                foreach(var mine in t.GetComponentsInChildren<Betty7JumpMineTrap>()) mine.enabled = false;
                foreach(var spike in t.GetComponentsInChildren<GroundSpikeTrap>()) spike.enabled = false;
            }
            bool locked = false, damaged = false, removed = false;
            trap.Damaged += t => damaged = true;
            deadline = Time.realtimeSinceStartup + 45;
            float crossed = Vector3.Dot(position-start,forward) + 1.6f;
            while (Vector3.Dot(enemy.transform.position-start,forward) < crossed)
            {
                if (trap && combat.CurrentTarget == trap.transform) locked = true;
                if (index == 8 && locked && !removed) removed = grid.RemoveTrap(trap);
                Check(Time.realtimeSinceStartup < deadline, $"stuck {id}/{index} enemy={enemy.transform.position} target={combat.CurrentTarget} trap={trap} hp={(trap ? trap.CurrentHealth : 0)} paused={follower.CombatMovementPaused}");
                yield return null;
            }
            if (index >= 9) Check(!locked && !damaged && trap,"walkable plate");
            else if (index == 8) Check(locked && removed && !grid.IsOccupied(origin),"active removal");
            else Check(locked && damaged && !grid.IsOccupied(origin),"crossed without clearing " + id);
            Debug.Log($"ROAD_CASE_PASS {index} {id} {position} locked={locked} damaged={damaged} removed={removed}");
            foreach(var t in row) if(t && grid.OwnsTrap(t)) grid.RemoveTrap(t);
            Object.Destroy(enemy.gameObject);
            int frame = Time.frameCount;
            while (Time.frameCount == frame) yield return null;
        }
    }
}
