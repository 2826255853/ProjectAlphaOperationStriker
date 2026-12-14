using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class FacilityNightLighting
{
    private enum Glow { Work, Warning, Core, Aviation }
    private readonly List<(Vector3 center, float radius, float bias, Glow group)> halos = new();

    private void BuildGlows()
    {
        var centers = new List<Vector3>();
        var corners = new List<Vector2>();
        var sizes = new List<Vector2>();
        var channels = new List<Color>();
        var indices = new List<int>();
        foreach (var (center, radius, bias, group) in halos)
        {
            int start = centers.Count;
            Color channel = Color.clear;
            channel[(int)group] = 1f;
            for (int i = 0; i < 4; i++)
            {
                centers.Add(center);
                corners.Add(new Vector2(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1));
                sizes.Add(new Vector2(radius, bias));
                channels.Add(channel);
            }
            indices.AddRange(new[] { start, start + 1, start + 2, start + 2, start + 1, start + 3 });
        }
        var mesh = Own(new Mesh { name = "Lamp halos" });
        mesh.SetVertices(centers);
        mesh.SetColors(channels);
        mesh.SetUVs(0, corners);
        mesh.SetUVs(1, sizes);
        mesh.SetTriangles(indices, 0);
        nightEffects.Add(Draw(mesh.name, mesh, glow).GetComponent<Renderer>());
        halos.Clear();
    }

    // The two boiler halls sit beyond the district road, leaving the freight approach open.
    private void BuildSkyline()
    {
        var brick = Surface("Oxidized cladding", new Color(.38f, .24f, .18f));
        var random = new System.Random(763);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 48f;
            float z = side < 0 ? -154f : -169f;
            for (int bay = -1; bay <= 1; bay++)
            {
                float center = x + bay * 19f;
                float height = random.Next(13, 24);
                Box(casing, new Vector3(center, height * .5f - 1, z), 19, height, 21);
                Box(steel, new Vector3(center, height - 1, z), 19.4f, .55f, 21.6f);
                Box(casing, new Vector3(center + 3, height, z), 8, 3, 9);
                for (int col = -3; col <= 3; col++)
                {
                    float strip = center + col * 2.5f;
                    Box(steel, new Vector3(strip - 1.2f, height * .5f - 1, z + 10.5f), .19f, height, .33f);
                    for (int row = 0; row < 3; row++)
                    {
                        var pane = new Vector3(strip, height - 3.4f - row * 3.6f, z + 10.53f);
                        Box(random.Next(5) < 2 ? window : steel, pane, 1.89f, 1.34f, .07f);
                        Box(casing, pane + Vector3.forward * .06f, .09f, 1.34f, .08f);
                    }
                }
            }
            for (int i = 0; i < 2; i++)
            {
                float height = 38f + 9f * i + 4f * side;
                var top = new Vector3(x + (i == 0 ? -12f : 6f), height, z - 3f);
                Round(brick, top - Vector3.up * (height * .5f), 4.2f, height);
                for (int band = 0; band < 3; band++)
                    Round(steel, top - Vector3.up * (2f + 4f * band), 4.25f, 1.65f);
                Round(casing, top, 4.8f, .68f);
                Obstruction(top + new Vector3(0, .34f, 2f));
                Plume(top);
            }
        }
    }

    private Mesh CreateShaft()
    {
        const int sides = 80;
        var vertices = new Vector3[sides * 2];
        var normals = new Vector3[vertices.Length];
        var indices = new int[sides * 6];
        for (int i = 0; i < sides; i++)
        {
            float angle = 2 * Mathf.PI * i / sides;
            var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            int a = 2 * i, b = (a + 2) % vertices.Length;
            vertices[a] = radial * .075f;
            vertices[a + 1] = radial + Vector3.forward;
            normals[a] = normals[a + 1] = (radial - Vector3.forward * .925f).normalized;
            indices[6 * i] = a;
            indices[6 * i + 1] = b;
            indices[6 * i + 2] = b + 1;
            indices[6 * i + 3] = a;
            indices[6 * i + 4] = b + 1;
            indices[6 * i + 5] = a + 1;
        }
        return Own(new Mesh { name = "Shaft", vertices = vertices, normals = normals, triangles = indices });
    }

    private void BuildAtmosphere()
    {
        var backdrop = Own(Instantiate(cube));
        backdrop.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        skyRenderer = Draw("Dusk sky", backdrop, sky).GetComponent<Renderer>();
        BuildGlows();
        foreach (int side in new[] { -1, 1 }) Plume(new Vector3(side * 147f, 17f, 18f));

        var particles = Drift("Dust", dust, 8f, 24f);
        motes = particles.transform;
        var main = particles.main;
        main.startSize = new ParticleSystem.MinMaxCurve(.012f, .031f);
        main.startSpeed = .12f;
        main.startColor = new Color(.91f, .79f, .61f, .46f);
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 7f;
        particles.Play();
    }

    private ParticleSystem Drift(string label, Material material, float life, float rate)
    {
        var p = new GameObject(label).AddComponent<ParticleSystem>();
        p.transform.SetParent(rig, false);
        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = p.main;
        main.duration = life;
        main.startLifetime = life;
        main.prewarm = true;
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 2 * Mathf.PI);
        var emission = p.emission;
        emission.rateOverTime = rate;
        var renderer = p.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        nightEffects.Add(renderer);
        return p;
    }

    private void Plume(Vector3 mouth)
    {
        var plume = Drift("Illuminated exhaust", smoke, 14f, 3f);
        plume.transform.position = mouth;
        var main = plume.main;
        main.startSpeed = 0;
        main.startSize = new ParticleSystem.MinMaxCurve(3.5f, 5f);
        var shape = plume.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .55f;
        var velocity = plume.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(.65f, 1.06f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.24f, 1.63f);
        velocity.z = new ParticleSystem.MinMaxCurve(-.25f, .25f);
        var size = plume.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .55f, 1f, 3.8f));
        var color = plume.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.98f, .54f, .28f), 0),
                new GradientColorKey(new Color(.27f, .35f, .48f), .32f),
                new GradientColorKey(new Color(.16f, .23f, .37f), 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.27f, .08f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        plume.Play();
    }
}
