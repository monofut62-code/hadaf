using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// Small things there are thousands of (leaves, blades, petals, windows, lamps of the meter): one mesh and one buffer a kind, one draw call each, and
    /// HaibaMany.shader puts every one in its place by its number. No GameObjects.
    public sealed class HaibaMany : MonoBehaviour
    {
        public enum Kind { Leaf, Grass, Petal, Window, Led }
        /// Place and scale; turn (a quaternion); colour, and how much of it is light; stretch, and a number of its own from 0 to 1.
        public struct Item { public Vector4 At, Turn, Colour, Size; public Item(Vector3 at, float scale, Quaternion q, Color c, float light, Vector3 size, float own) { At = new Vector4(at.x, at.y, at.z, scale); Turn = new Vector4(q.x, q.y, q.z, q.w); c = c.linear; Colour = new Vector4(c.r, c.g, c.b, light); Size = new Vector4(size.x, size.y, size.z, own); } }
        sealed class Batch { public Mesh Mesh; public Kind Of; public GraphicsBuffer Items; public Material Look; public RenderParams How; }
        readonly List<Batch> _all = new List<Batch>(); readonly Dictionary<Kind, Mesh> _shapes = new Dictionary<Kind, Mesh>(); public Material Look; public static bool On = true; public int Count { get; private set; }

        /// `cell`: how wide, in metres, a part is that is drawn or left out together, by whether the camera sees any of it.
        public void Add(Kind kind, List<Item> items, bool shadow, float cell)
        {
            var parts = new Dictionary<(int, int), List<Item>>(); foreach (var i in items) { var k = (Mathf.FloorToInt(i.At.x / cell), Mathf.FloorToInt(i.At.z / cell)); if (!parts.TryGetValue(k, out var l)) parts[k] = l = new List<Item>(); l.Add(i); } foreach (var l in parts.Values) Add(kind, l, shadow);
        }

        /// All of one kind go.
        public void Clear(Kind kind) { foreach (var b in _all) if (b.Of == kind) { Count -= b.Items.count; b.Items.Release(); Destroy(b.Look); } _all.RemoveAll(b => b.Of == kind); }

        public int Parts => _all.Count;
        void Add(Kind kind, List<Item> items, bool shadow)
        {
            if (items.Count == 0) return; if (!_shapes.TryGetValue(kind, out var shape)) _shapes[kind] = shape = Shape(kind); var b = new Batch { Of = kind, Mesh = shape, Items = new GraphicsBuffer(GraphicsBuffer.Target.Structured, items.Count, 64), Look = new Material(Look) }; b.Items.SetData(items); b.Look.SetBuffer("_Items", b.Items); b.Look.SetFloat("_Kind", (int)kind);
            var box = new Bounds(items[0].At, Vector3.one); foreach (var i in items) box.Encapsulate(new Bounds(i.At, Vector3.one * 3f)); b.How = new RenderParams(b.Look) { worldBounds = box, shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, layer = kind == Kind.Petal || kind == Kind.Grass ? StreetLook.NotMirrored : 0 };
            _all.Add(b); Count += items.Count;
        }

        void LateUpdate() { if (On) foreach (var b in _all) Graphics.RenderMeshPrimitives(b.How, b.Mesh, 0, b.Items.count); }
        void OnDestroy() { foreach (var b in _all) { b.Items.Release(); Destroy(b.Look); } _all.Clear(); foreach (var m in _shapes.Values) Destroy(m); _shapes.Clear(); }

        static Mesh Shape(Kind kind)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }
            void P(Vector3 p, Vector3 q, float x, float y) { v.Add(p); n.Add(q.normalized); uv.Add(new Vector2(x, y)); }
            if (kind == Kind.Leaf || kind == Kind.Petal)
            {   // a pointed blade folded along its middle, facing +z
                float fold = kind == Kind.Leaf ? 0.12f : 0.22f; P(new Vector3(0f, -0.5f, 0f), Vector3.forward, 0.5f, 0f); P(new Vector3(-0.36f, -0.02f, fold), new Vector3(0.35f, 0f, 1f), 0f, 0.45f); P(new Vector3(0f, 0.02f, 0f), Vector3.forward, 0.5f, 0.5f); P(new Vector3(0.36f, -0.02f, fold), new Vector3(-0.35f, 0f, 1f), 1f, 0.45f); P(new Vector3(0f, 0.55f, -0.05f), Vector3.forward, 0.5f, 1f);
                Tri(0, 1, 2); Tri(0, 2, 3); Tri(1, 4, 2); Tri(2, 4, 3);
            }
            else if (kind == Kind.Grass)
                for (int k = 0; k < 6; k++)
                {   // six blades from one root, each leaning its own way
                    float a = k * 1.047f + 0.4f * (k % 2), h = 0.65f + 0.35f * ((k * 7 % 5) / 4f), lean = 0.25f + 0.10f * (k % 3); var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var s = new Vector3(-o.z, 0f, o.x) * 0.055f; int i = v.Count; var up = Vector3.up + o * 0.4f;
                    P(o * 0.05f - s, up, 0f, 0f); P(o * 0.05f + s, up, 1f, 0f); P(o * (0.05f + lean * 0.35f) + Vector3.up * (h * 0.55f) - s * 0.8f, up, 0f, 0.55f); P(o * (0.05f + lean * 0.35f) + Vector3.up * (h * 0.55f) + s * 0.8f, up, 1f, 0.55f); P(o * (0.05f + lean) + Vector3.up * h, up, 0.5f, 1f);
                    Tri(i, i + 2, i + 1); Tri(i + 1, i + 2, i + 3); Tri(i + 2, i + 4, i + 3);
                }
            else
                for (int f = 0; f < 5; f++)
                {   // a box without its back, front towards -z
                    var q = f == 0 ? Vector3.back : f == 1 ? Vector3.left : f == 2 ? Vector3.right : f == 3 ? Vector3.up : Vector3.down; var side = f < 3 ? Vector3.Cross(Vector3.up, q) : Vector3.right; var up = Vector3.Cross(q, side); int i = v.Count;
                    for (int c = 0; c < 4; c++) { float x = c % 2 - 0.5f, y = c / 2 - 0.5f; P(q * 0.5f + side * x + up * y, q, f == 0 ? 0.5f - x : -1f, f == 0 ? y + 0.5f : -1f); }
                    Tri(i, i + 1, i + 2); Tri(i + 1, i + 3, i + 2);
                }
            var m = new Mesh { name = kind.ToString() }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); return m;
        }
    }
}
