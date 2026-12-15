#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class RedMantleStateMachineTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private MonsterPathGrid grid;
    private MonsterPathFollower follower;
    private RedMantleStateMachine machine;
    private EnemyHealth enemyHealth;
    private PlayerHealth player;

    [SetUp]
    public void SetUp()
    {
        grid = Create("Road", Vector3.zero).AddComponent<MonsterPathGrid>();
        for (int x = 0; x < 30; x++) grid.SetOpen(new Vector2Int(x, 1), true);
        GameObject enemy = Create("RedMantle", new Vector3(1.5f, 0f, 1.5f));
        enemy.transform.rotation = Quaternion.LookRotation(Vector3.right);
        follower = enemy.AddComponent<MonsterPathFollower>();
        enemyHealth = enemy.AddComponent<EnemyHealth>();
        machine = enemy.AddComponent<RedMantleStateMachine>();
        Invoke(enemyHealth, "Awake");
        Invoke(machine, "Awake");
        follower.Initialize(grid, null, new Vector3(29f, 0f, 1.5f), Vector3.right, 2.5f);
        player = Create("Player", new Vector3(10.5f, 0f, 1.5f)).AddComponent<PlayerHealth>();
        Invoke(player, "Awake");
        Invoke(player, "OnEnable");
        Assert.That(PlayerHealth.Instance, Is.SameAs(player));
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
            if (objects[i] != null) Object.DestroyImmediate(objects[i]);
        objects.Clear();
    }

    [Test]
    public void PatrolIsDefaultAndMeleeAlternatesLeftRight()
    {
        Assert.That(machine.State, Is.EqualTo(RedMantleState.PatrolRun));
        player.transform.position = new Vector3(2.2f, 0f, 1.5f);
        Tick(0.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.MeleeLeft));
        Assert.That(machine.LastMeleeSide, Is.EqualTo(-1));
        Tick(0.6f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.PatrolRun));
        Tick(1.3f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.MeleeRight));
        Assert.That(machine.LastMeleeSide, Is.EqualTo(1));
    }

    [Test]
    public void FanMustBeHeldForTwoSecondsBeforeWindupAndChase()
    {
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        Tick(1.5f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.PatrolRun));
        Assert.That(machine.LockAccumulatedSeconds, Is.GreaterThan(1.4f));
        // 离开扇形后计时清零
        player.transform.position = new Vector3(1.5f, 0f, -7f);
        Tick(0.1f);
        Assert.That(machine.LockAccumulatedSeconds, Is.EqualTo(0f));
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        Tick(2.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.LockWindup));
        Assert.That(follower.CombatMovementPaused, Is.True, "前摇必须停步");
        Tick(2.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.JumpSlashChase));
        Assert.That(follower.CombatMovementPaused, Is.False);
        Assert.That(machine.ChaseElapsedSeconds, Is.LessThan(0.1f));
    }

    [Test]
    public void ChaseTimesOutAfterTenSecondsAndCooldownPreventsRelock()
    {
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        Tick(2.05f);
        Tick(2.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.JumpSlashChase));
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        for (int i = 0; i < 12; i++) Tick(1f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.PatrolRun));
        Assert.That(machine.LockCooldownRemaining, Is.GreaterThan(0f));
        player.transform.position = new Vector3(2.2f, 0f, 1.5f);
        // 冷却期即使贴身也不会重新进入前摇
        Tick(0.05f);
        Assert.That(machine.State, Is.Not.EqualTo(RedMantleState.LockWindup));
    }

    [Test]
    public void PlayerLeavingGridEndsLockOn()
    {
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        Tick(2.05f);
        Tick(2.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.JumpSlashChase));
        player.transform.position = new Vector3(10.5f, 0f, -5f);
        Tick(0.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.PatrolRun));
    }

    [Test]
    public void JumpSlashTriggersAndDamagesNearbyPlayer()
    {
        player.transform.position = new Vector3(10.5f, 0f, 1.5f);
        Tick(2.05f);
        Tick(2.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.JumpSlashChase));
        player.transform.position = new Vector3(3.5f, 0f, 1.5f);
        Tick(0.05f);
        Assert.That(machine.State, Is.EqualTo(RedMantleState.JumpSlashAttack));
        Tick(0.35f);
        Assert.That(player.CurrentHealth, Is.LessThan(100f));
    }

    private void Tick(float dt)
    {
        machine.GetType().GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(machine, new object[] { dt });
    }

    private GameObject Create(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        objects.Add(go);
        return go;
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);
    }
}
#endif
