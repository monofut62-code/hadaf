using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

/// Stage 1 (before URP exists): add URP and the Test Framework at the versions
/// this editor resolves. Unity -batchmode -projectPath spikes/unity -executeMethod AddPackages.Run -quit
public static class AddPackages
{
    public static void Run()
    {
        foreach (var id in new[] { "com.unity.render-pipelines.universal", "com.unity.test-framework", "com.unity.ugui" })
        {
            var req = Client.Add(id);
            while (!req.IsCompleted) Thread.Sleep(200);
            Debug.Log($"SPIKE package {id}: {req.Status} {(req.Result != null ? req.Result.version : req.Error?.message)}");
        }
    }
}
