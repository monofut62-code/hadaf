using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// Shows a goal's net (NetCloth) and lends the ball to it once a goal is given.
    public sealed class StreetNet
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct End { public Vector3 At, Other; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Fixed { public Color32 Colour; public float Side; }
        static readonly VertexAttributeDescriptor[] Layout = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 0), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 1), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 1, 1) };
        readonly NetCloth _cloth; readonly Mesh _mesh; readonly End[] _ends; readonly float _side, _line; readonly GameObject _go;

        /// `two`: a second colour, in bands of `band` cords; 0 for one colour only.
        public StreetNet(Transform parent, Material look, float side, float line, float halfWidth, float height, float depth, float cell, Color one, Color two, int band)
        {
            _side = side; _line = line; _cloth = new NetCloth(halfWidth, height, depth, cell, 0.14f); int n = _cloth.Cords; _ends = new End[n * 4]; var still = new Fixed[n * 4]; var idx = new ushort[n * 6];
            for (int i = 0; i < n; i++)
            {
                int a = _cloth.A[i]; var c = band > 0 && Mathf.FloorToInt((_cloth.Z[a] + halfWidth + 0.01f) / (cell * band)) % 2 == 1 ? two : one;
                for (int k = 0; k < 4; k++) still[i * 4 + k] = new Fixed { Colour = c, Side = k == 0 || k == 3 ? -1f : 1f }; int v = i * 4, t = i * 6; idx[t] = (ushort)v; idx[t + 1] = (ushort)(v + 1); idx[t + 2] = (ushort)(v + 2); idx[t + 3] = (ushort)(v + 2); idx[t + 4] = (ushort)(v + 1); idx[t + 5] = (ushort)(v + 3);
            }
            _mesh = new Mesh { name = "Net" }; _mesh.MarkDynamic(); _mesh.SetVertexBufferParams(n * 4, Layout); _mesh.SetVertexBufferData(still, 0, 0, n * 4, 1); _mesh.SetIndexBufferParams(n * 6, IndexFormat.UInt16); _mesh.SetIndexBufferData(idx, 0, 0, n * 6); _mesh.subMeshCount = 1; _mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6), MeshUpdateFlags.DontRecalculateBounds); _mesh.bounds = new Bounds(new Vector3(side * line, 1f, 0f), Vector3.one * 8f); Draw();
            _go = new GameObject("Net", typeof(MeshFilter), typeof(MeshRenderer)); _go.transform.SetParent(parent, false); _go.GetComponent<MeshFilter>().sharedMesh = _mesh; var r = _go.GetComponent<MeshRenderer>(); r.sharedMaterial = look; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
        }

        void Draw()
        {
            var x = _cloth.X; var y = _cloth.Y; var z = _cloth.Z;
            for (int i = 0; i < _cloth.Cords; i++) { int p = _cloth.A[i], q = _cloth.B[i]; var a = new Vector3(_side * (_line + x[p]), y[p], z[p]); var b = new Vector3(_side * (_line + x[q]), y[q], z[q]); _ends[i * 4] = _ends[i * 4 + 1] = new End { At = a, Other = b }; _ends[i * 4 + 2] = _ends[i * 4 + 3] = new End { At = b, Other = a }; }
            _mesh.SetVertexBufferData(_ends, 0, 0, _ends.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
        }

        public void Enter(Vector3 at, Vector3 speed) => _cloth.Enter(Mathf.Clamp(_side * at.x - _line, 0f, 0.8f), Mathf.Clamp(at.y, 0.14f, 2f), Mathf.Clamp(at.z, -1.65f, 1.65f), Mathf.Max(3f, _side * speed.x), speed.y, speed.z);
        public void Move(float dt) { if (!_cloth.Awake) return; _cloth.Move(dt); Draw(); }
        /// Where the ball is while the net has it.
        public bool Has => _cloth.Has;
        public Vector3 Ball => new Vector3(_side * (_line + _cloth.Bx), _cloth.By, _cloth.Bz);
        public void Leave() => _cloth.Leave();
        public void Gone() { Object.Destroy(_mesh); Object.Destroy(_go); }
    }
}
