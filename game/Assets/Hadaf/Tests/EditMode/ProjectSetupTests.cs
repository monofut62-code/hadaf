using NUnit.Framework;
using UnityEngine.Rendering;

namespace Hadaf.Tests
{
    /// Project settings the build depends on (found broken in the first benchmark capture, 2026-12-11).
    public class ProjectSetupTests
    {
        [Test] public void UrpIsTheActiveRenderPipeline()
        {
            var rp = GraphicsSettings.defaultRenderPipeline;
            Assert.IsNotNull(rp, "no render pipeline asset assigned: URP materials render magenta");
            StringAssert.Contains("Universal", rp.GetType().Name);
        }
    }
}
