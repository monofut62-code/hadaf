using NUnit.Framework;
using Spike;
using UnityEngine;

public class BallSimTests
{
    const float Dt = 1f / 120f;

    static (Vector3 pos, float apex, int steps) Fly(Vector3 v0, Vector3 w0, int seed)
    {
        var b = new BallSim();
        b.Reset(new Vector3(0, BallSim.R, 0), seed);
        b.Kick(v0, w0);
        float apex = 0f; int steps = 0;
        while (steps < 1200)
        {
            b.Step(Dt); steps++;
            apex = Mathf.Max(apex, b.Pos.y);
            if (b.Pos.y <= BallSim.R + 1e-6f && steps > 5) break;
        }
        return (b.Pos, apex, steps);
    }

    static Vector3 Launch(float speed, float deg) =>
        new Vector3(0, Mathf.Sin(deg * Mathf.Deg2Rad), -Mathf.Cos(deg * Mathf.Deg2Rad)) * speed;

    [Test] public void DragCrisisShape()
    {
        Assert.AreEqual(0.45f, BallSim.DragCoefficient(8f), 1e-4f);
        Assert.AreEqual(0.17f, BallSim.DragCoefficient(20f), 1e-4f);
        float mid = BallSim.DragCoefficient(13.5f);
        Assert.That(mid < 0.45f && mid > 0.17f);
    }

    [Test] public void Range25ms20deg()
    {
        var r = Fly(Launch(25f, 20f), Vector3.zero, 7);
        float range = new Vector2(r.pos.x, r.pos.z).magnitude;
        Debug.Log($"range={range:F2} apex={r.apex:F2}");
        Assert.That(range > 28f && range < 40f, $"range {range}");
    }

    [Test] public void MagnusCurves()
    {
        var r = Fly(Launch(25f, 20f), new Vector3(0, 8f, 0), 7);
        Assert.That(Mathf.Abs(r.pos.x) > 1f, $"lateral {r.pos.x}");
    }

    [Test] public void TopspinDipsMoreThanBackspin()
    {
        var top = Fly(Launch(25f, 20f), new Vector3(-10f, 0, 0), 7);
        var back = Fly(Launch(25f, 20f), new Vector3(10f, 0, 0), 7);
        Assert.Less(top.apex, back.apex);
    }

    [Test] public void Deterministic()
    {
        var a = Fly(new Vector3(3, 6, -22), new Vector3(0, 2, 1), 42);
        var b = Fly(new Vector3(3, 6, -22), new Vector3(0, 2, 1), 42);
        Assert.AreEqual(a.pos, b.pos);
        Assert.AreEqual(a.steps, b.steps);
    }

    [Test] public void RollDistance8ms()
    {
        var b = new BallSim();
        b.Reset(new Vector3(0, BallSim.R, 0));
        b.Kick(new Vector3(0, 0, -8f), Vector3.zero);
        int n = 0;
        while (b.Vel.magnitude > 0.05f && n < 7200) { b.Step(Dt); n++; }
        float d = Mathf.Abs(b.Pos.z);
        Debug.Log($"roll={d:F1} m in {n * Dt:F1} s");
        Assert.That(d > 30f && d < 90f, $"roll {d}");
    }

    [Test] public void IntegratorCost()
    {
        var b = new BallSim();
        b.Kick(new Vector3(5, 8, -20), new Vector3(1, 3, 0));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 10000; i++) b.Step(Dt);
        double us = sw.Elapsed.TotalMilliseconds * 1000.0 / 10000.0;
        Debug.Log($"integrator {us:F3} us/step");
        Assert.Less(us, 50.0);
    }
}
