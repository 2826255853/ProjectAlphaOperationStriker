using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class FlamethrowerBodyContactValidation
{
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try
        {
            var trap = new GameObject("Wall flamethrower").AddComponent<FlamethrowerTrap>();
            trap.transform.SetPositionAndRotation(new Vector3(7f, 1.37f, -72f), Quaternion.Euler(0f, 90f, 0f));
            FlamethrowerTimingValidation.InitializeInEditMode(trap);

            var enemy = new GameObject("Feet-pivot enemy").AddComponent<EnemyHealth>();
            enemy.ResetHealth();
            var body = new GameObject("Body");
            body.transform.SetParent(enemy.transform, false);
            var collider = body.AddComponent<BoxCollider>();
            collider.center = Vector3.up * .9f;
            collider.size = new Vector3(.6f, 1.8f, .6f);

            Move(enemy, trap, 0f, -1.37f, 6.65f);
            Check(trap.IsInAttackVolume(enemy), "feet below the spray and body in contact");
            Move(enemy, trap, 1.25f, -1.37f, 6.65f);
            Check(trap.IsInAttackVolume(enemy), "body grazes the side of the spray");
            Move(enemy, trap, 1.35f, -1.37f, 6.65f);
            Check(!trap.IsInAttackVolume(enemy), "body is clear of the side");
            Move(enemy, trap, 0f, -1.37f, 10.3f);
            Check(trap.IsInAttackVolume(enemy), "body touches the far face at ten metres");
            Move(enemy, trap, 0f, -1.37f, 10.35f);
            Check(!trap.IsInAttackVolume(enemy), "body is wholly beyond ten metres");
            Move(enemy, trap, 0f, -1.37f, -.35f);
            Check(!trap.IsInAttackVolume(enemy), "body is behind the spray");
            Move(enemy, trap, 0f, 1.05f, 6.65f);
            Check(!trap.IsInAttackVolume(enemy), "body is above the spray");
            Move(enemy, trap, 0f, -2.9f, 6.65f);
            Check(!trap.IsInAttackVolume(enemy), "body is below the spray");

            collider.isTrigger = true;
            Move(enemy, trap, 0f, -1.37f, 6.65f);
            Check(!trap.IsInAttackVolume(enemy), "sensor trigger does not count as a body");
            Move(enemy, trap, 0f, 0f, 6.65f);
            Check(trap.IsInAttackVolume(enemy), "root fallback works for an enemy with only a sensor");
            collider.enabled = false;
            collider.isTrigger = false;
            Check(trap.IsInAttackVolume(enemy), "root fallback works when the body collider is disabled");

            collider.enabled = true;
            Move(enemy, trap, 0f, -1.37f, 6.65f);
            trap.Tick(.11f);
            Check(trap.State == FlamethrowerTrap.AttackState.Spraying && enemy.CurrentHealth == 80f,
                "body contact drives both trigger and damage");
            trap.Tick(.01f);
            Check(enemy.CurrentHealth == 80f && enemy.GetComponent<FireStatusEffect>() != null,
                "direct damage happens once and ignites the enemy");
            Debug.Log("FLAMETHROWER_BODY_CONTACT_PASS: 13 assertions");
        }
        finally
        {
            foreach (GameObject root in scene.GetRootGameObjects()) Object.DestroyImmediate(root);
        }
    }

    private static void Move(EnemyHealth enemy, FlamethrowerTrap trap, float x, float y, float z)
    {
        enemy.transform.position = trap.AttackVolumeMatrix.MultiplyPoint3x4(new Vector3(x, y, z));
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
