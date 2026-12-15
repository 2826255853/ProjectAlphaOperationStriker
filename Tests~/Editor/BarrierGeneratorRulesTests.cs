using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>EditMode rules acceptance for the barrier generator; staged temporarily from Tests~/Editor.</summary>
public sealed class BarrierGeneratorRulesTests
{
    private readonly List<Object> owned = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = owned.Count - 1; i >= 0; i--)
            if (owned[i] != null) Object.DestroyImmediate(owned[i]);
        owned.Clear();
    }

    private T Own<T>(T value) where T : Object { owned.Add(value); return value; }

    private TrapDefinition Definition(string id = "test")
    {
        var definition = Own(ScriptableObject.CreateInstance<TrapDefinition>());
        typeof(TrapDefinition).GetField("trapId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(definition, id);
        return definition;
    }

    private TrapInstance MakeTrap(string name, Vector3 position, float health, float maxHealth = 100f)
    {
        var go = Own(new GameObject(name));
        go.transform.position = position;
        var trap = go.AddComponent<TrapInstance>();
        typeof(TrapInstance).GetField("maxHealth", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(trap, maxHealth);
        typeof(TrapInstance).GetField("healthInitialized", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(trap, true);
        typeof(TrapInstance).GetProperty("CurrentHealth").SetValue(trap, health);
        Call(trap, "OnEnable");
        return trap;
    }

    private BarrierGeneratorTrap MakeGenerator(Vector3 position)
    {
        var go = Own(new GameObject("Barrier Generator"));
        go.transform.position = position;
        var trap = go.AddComponent<TrapInstance>();
        typeof(TrapInstance).GetField("maxHealth", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(trap, 100f);
        typeof(TrapInstance).GetField("healthInitialized", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(trap, true);
        typeof(TrapInstance).GetProperty("CurrentHealth").SetValue(trap, 100f);
        var generator = go.AddComponent<BarrierGeneratorTrap>();
        Call(trap, "OnEnable");
        Call(generator, "OnEnable");
        return generator;
    }

    [Test]
    public void LevelOneHas100HealthAnd200Energy()
    {
        var generator = MakeGenerator(Vector3.zero);
        var trap = generator.GetComponent<TrapInstance>();
        Assert.That(trap.MaxHealth, Is.EqualTo(100f));
        Assert.That(generator.MaxEnergy, Is.EqualTo(200f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(200f));
        Assert.That(generator.RepairPercentPerEnergy, Is.EqualTo(0.01f));
    }

    [Test]
    public void OutsideAttackConsumesEnergyOneForOneAndDoesNotDamageInsideTrap()
    {
        var generator = MakeGenerator(Vector3.zero);
        var inside = MakeTrap("Inside", new Vector3(2f, 0f, 0f), 100f);
        float t = Time.time;
        generator.Tick(t + 0.1f);
        Assert.That(generator.IsBarrierActive, Is.True);
        inside.TakeDamageFrom(50f, new Vector3(20f, 0f, 0f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(150f));
        Assert.That(inside.CurrentHealth, Is.EqualTo(100f));
        Assert.That(generator.AbsorbedDamage, Is.EqualTo(50f));
    }

    [Test]
    public void AttackFromInsideDoesNotHitBarrier()
    {
        var generator = MakeGenerator(Vector3.zero);
        var inside = MakeTrap("Inside", new Vector3(2f, 0f, 0f), 100f);
        generator.Tick(Time.time + 0.1f);
        inside.TakeDamageFrom(50f, new Vector3(1f, 0f, 0f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(200f));
        Assert.That(inside.CurrentHealth, Is.EqualTo(50f));
    }

    [Test]
    public void RechargeStartsAfterFiveSecondsWithoutEnergyConsumption()
    {
        var generator = MakeGenerator(Vector3.zero);
        float t = Time.time;
        generator.Tick(t + 0.1f);
        generator.ConsumeEnergy(50f, t + 0.2f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(150f));
        generator.Tick(t + 5.19f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(150f));
        generator.Tick(t + 5.21f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(170f));
        generator.Tick(t + 6.21f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(190f));
        generator.Tick(t + 7.21f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(200f));
    }

    [Test]
    public void HealthLossInterruptsRechargeCountdown()
    {
        var generator = MakeGenerator(Vector3.zero);
        float t = Time.time;
        generator.Tick(t + 0.1f);
        generator.ConsumeEnergy(50f, t + 0.2f);
        generator.Tick(t + 4f);
        // A direct hit that actually lowers generator health restarts the 5s delay.
        generator.GetComponent<TrapInstance>().TakeDamageFrom(10f, new Vector3(1f, 0f, 0f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(150f));
        Assert.That(generator.GetComponent<TrapInstance>().CurrentHealth, Is.EqualTo(90f));
        float hitAt = Time.time;
        generator.Tick(hitAt + 4.9f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(150f));
        generator.Tick(hitAt + 5.01f);
        Assert.That(generator.CurrentEnergy, Is.EqualTo(170f));
    }

    [Test]
    public void RepairsAtMostTwoTrapsOncePerSecondForTenEnergyAndTenPercentHealth()
    {
        var generator = MakeGenerator(Vector3.zero);
        var a = MakeTrap("A", new Vector3(2f, 0f, 0f), 50f);
        var b = MakeTrap("B", new Vector3(-2f, 0f, 0f), 60f);
        var c = MakeTrap("C", new Vector3(0f, 0f, 2f), 70f);
        var outside = MakeTrap("Outside", new Vector3(20f, 0f, 0f), 50f);
        float t = Time.time;
        generator.Tick(t + 1f);
        Assert.That(a.CurrentHealth, Is.EqualTo(60f));
        Assert.That(b.CurrentHealth, Is.EqualTo(70f));
        Assert.That(c.CurrentHealth, Is.EqualTo(70f));
        Assert.That(outside.CurrentHealth, Is.EqualTo(50f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(180f));
        Assert.That(generator.RepairCount, Is.EqualTo(2));
        generator.Tick(t + 1.5f);
        Assert.That(a.CurrentHealth, Is.EqualTo(60f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(180f));
        generator.Tick(t + 2.1f);
        Assert.That(a.CurrentHealth + b.CurrentHealth + c.CurrentHealth, Is.EqualTo(220f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(160f));
    }

    [Test]
    public void OneTrapIsRepairedByAtMostOneGenerator()
    {
        var g1 = MakeGenerator(Vector3.zero);
        var g2 = MakeGenerator(new Vector3(1f, 0f, 0f));
        var target = MakeTrap("Target", new Vector3(2f, 0f, 0f), 50f);
        float t = Time.time;
        g1.Tick(t + 1f);
        g2.Tick(t + 1f);
        g1.Tick(t + 1.5f);
        g2.Tick(t + 1.5f);
        Assert.That(target.CurrentHealth, Is.EqualTo(60f), "only one generator may repair a target per interval");
        Assert.That((g1.RepairCount == 1 && g2.RepairCount == 0) || (g1.RepairCount == 0 && g2.RepairCount == 1), Is.True);
        g1.Tick(t + 2.1f);
        g2.Tick(t + 2.1f);
        Assert.That(target.CurrentHealth, Is.EqualTo(70f));
    }

    [Test]
    public void UpgradeRaisesEnergyCapAndRepairPercentPerEnergy()
    {
        var generator = MakeGenerator(Vector3.zero);
        var trap = generator.GetComponent<TrapInstance>();
        typeof(TrapInstance).GetField("upgradeMultipliers", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(trap, new TrapUpgradeMultipliers(1f, 1.5f, 1f, 1.5f));
        Call(generator, "OnUpgradeStateChanged", trap, trap.UpgradeState);
        Assert.That(generator.MaxEnergy, Is.EqualTo(300f));
        Assert.That(generator.CurrentEnergy, Is.EqualTo(300f));
        Assert.That(generator.RepairPercentPerEnergy, Is.EqualTo(0.015f));
    }

    private static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
}








