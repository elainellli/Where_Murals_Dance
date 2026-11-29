using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using Float2 = System.Numerics.Vector2;

namespace WallDance
{
    public sealed class ProceduralRibbon : MonoBehaviour
    {
        [SerializeField] private Texture2D ribbonTexture;
        [Header("World units: 1 Unit = 100 design pixels")]
        [SerializeField] private RibbonVisualSettings settings = new RibbonVisualSettings();

        [StructLayout(LayoutKind.Sequential)]
        private struct MeshVertex
        {
            public Vector3 position;
            public Color32 color;
            public Vector2 uv;
        }

        private sealed class Chunk
        {
            public GameObject gameObject;
            public Mesh mesh;
            public MeshVertex[] buffer;
            public int start;
            public int capacity;
            public int rows;
            public int uploads;
            public Bounds bounds;
        }

        private readonly List<Chunk> chunks = new List<Chunk>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private RibbonVisualModel model;
        private Material material;
        private GameObject worldRoot;
        private Mesh activeMesh;
        private int cachedSegments;
        private double lastGameTime;
        private float[] textureBottom;
        private float[] textureTop;
        private int firstTextureColumn;
        private int lastTextureColumn;
        private float textureRepeatLength;
        private int chunkSize;

        public RibbonVisualModel Model => model;
        public RibbonVisualSettings Settings => settings;
        public int StaticChunkCount => chunks.Count;
        public int CachedSegments => cachedSegments;
        public Mesh ActiveMesh => activeMesh;
        public Transform WorldRoot => worldRoot.transform;
        public Texture2D Texture => ribbonTexture;
        public Mesh StaticMeshAt(int index) => chunks[index].mesh;
        public int StaticUploadsAt(int index) => chunks[index].uploads;

        public void ResetTrail(Vector3 head)
        {
            settings.Validate();
            if (material == null) Initialize();
            else if (material.mainTexture != ribbonTexture)
            {
                if (ribbonTexture == null || !ribbonTexture.isReadable)
                    throw new InvalidOperationException("Assign a readable PNG ribbon texture.");
                material.mainTexture = ribbonTexture;
                BuildTextureProfile();
            }
            textureRepeatLength = settings.textureLength;
            chunkSize = settings.chunkSegments;
            foreach (Chunk chunk in chunks)
            {
                chunk.gameObject.SetActive(false);
                Destroy(chunk.mesh);
                Destroy(chunk.gameObject);
            }
            chunks.Clear();
            cachedSegments = 0;
            activeMesh.Clear();
            model = new RibbonVisualModel(settings, new Float2(head.x, head.y));
            lastGameTime = 0;
        }

        private void Initialize()
        {
            if (ribbonTexture == null || !ribbonTexture.isReadable)
                throw new InvalidOperationException("Assign a readable PNG ribbon texture.");
            Shader shader = Resources.Load<Shader>("ProceduralRibbon");
            if (shader == null) throw new InvalidOperationException("ProceduralRibbon.shader is missing.");
            material = new Material(shader) { mainTexture = ribbonTexture };
            BuildTextureProfile();
            // All mesh vertices are world coordinates; neither player nor camera owns this root.
            worldRoot = new GameObject("Ribbon world history");
            worldRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            activeMesh = new Mesh { name = "Dynamic and solidifying ribbon" };
            activeMesh.MarkDynamic();
            CreateRenderer("Dynamic and solidifying ribbon", activeMesh);
        }

        private GameObject CreateRenderer(string name, Mesh mesh)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(worldRoot.transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 5;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return obj;
        }

        public void RecordPosition(double time, Vector3 head)
        {
            model.Record(new Float2(head.x, head.y), time);
        }

        public void UpdateRibbon(double gameTime, bool completed)
        {
            double dt = Math.Max(0, gameTime - lastGameTime);
            lastGameTime = gameTime;
            if (completed)
            {
                model.Complete();
                if (dt == 0) dt = Time.unscaledDeltaTime;
            }
            model.Advance(dt);
            material.SetFloat("_DynamicOpacity", settings.dynamicOpacity);
            material.SetFloat("_StaticOpacity", settings.staticOpacity);
            material.SetFloat("_HeadX", model.Head.X);
            material.SetFloat("_MaxTrailLength", settings.maxTrailLength);
            CacheFrozenRows();
            UpdateActiveMesh();
        }

        private void BuildTextureProfile()
        {
            Color32[] pixels = ribbonTexture.GetPixels32();
            int width = ribbonTexture.width;
            int height = ribbonTexture.height;
            textureBottom = new float[width];
            textureTop = new float[width];
            firstTextureColumn = width;
            lastTextureColumn = -1;
            for (int x = 0; x < width; x++)
            {
                int bottom = height;
                int top = -1;
                for (int y = 0; y < height; y++)
                    if (pixels[y * width + x].a > 32)
                    {
                        bottom = Math.Min(bottom, y);
                        top = y;
                    }
                if (top < bottom) continue;
                textureBottom[x] = Math.Max(0, bottom - 0.5f) / height;
                textureTop[x] = Math.Min(height, top + 1.5f) / height;
                firstTextureColumn = Math.Min(firstTextureColumn, x);
                lastTextureColumn = x;
            }
            if (lastTextureColumn <= firstTextureColumn)
                throw new InvalidOperationException("Ribbon PNG has no visible strip.");
            for (int x = firstTextureColumn; x <= lastTextureColumn; x++)
                if (textureTop[x] <= textureBottom[x])
                    throw new InvalidOperationException("Ribbon PNG must contain one continuous horizontal strip.");
        }

        private void TextureCoordinates(float distance, out Vector2 top, out Vector2 bottom)
        {
            // Mirrored repetition joins the same image edge on both sides of each repeat.
            float phase = distance / textureRepeatLength;
            phase -= (float)Math.Floor(phase / 2) * 2;
            if (phase > 1) phase = 2 - phase;
            float column = Mathf.Lerp(firstTextureColumn, lastTextureColumn, phase);
            int a = (int)column;
            int b = Math.Min(a + 1, lastTextureColumn);
            float blend = column - a;
            float u = (column + 0.5f) / ribbonTexture.width;
            top = new Vector2(u, Mathf.Lerp(textureTop[a], textureTop[b], blend));
            bottom = new Vector2(u, Mathf.Lerp(textureBottom[a], textureBottom[b], blend));
        }

        private void Pair(RibbonRow row, out MeshVertex left, out MeshVertex right)
        {
            TextureCoordinates(row.Distance, out Vector2 top, out Vector2 bottom);
            var phase = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(row.Solid * 255));
            left = new MeshVertex { position = new Vector3(row.Left.X, row.Left.Y, 0), color = phase, uv = top };
            right = new MeshVertex { position = new Vector3(row.Right.X, row.Right.Y, 0), color = phase, uv = bottom };
        }

        private Chunk NewChunk(int start)
        {
            int capacity = chunkSize;
            var mesh = new Mesh { name = "Frozen ribbon " + chunks.Count };
            mesh.SetVertexBufferParams((capacity + 1) * 2,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetIndexBufferParams(capacity * 6, IndexFormat.UInt16);
            var indices = new ushort[capacity * 6];
            for (int i = 0; i < capacity; i++)
            {
                int v = i * 2;
                int t = i * 6;
                indices[t] = (ushort)v;
                indices[t + 1] = (ushort)(v + 1);
                indices[t + 2] = (ushort)(v + 2);
                indices[t + 3] = (ushort)(v + 2);
                indices[t + 4] = (ushort)(v + 1);
                indices[t + 5] = (ushort)(v + 3);
            }
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0));
            var chunk = new Chunk
            {
                mesh = mesh, start = start, capacity = capacity,
                buffer = new MeshVertex[(capacity + 1) * 2],
                gameObject = CreateRenderer(mesh.name, mesh)
            };
            chunks.Add(chunk);
            return chunk;
        }

        private void CacheFrozenRows()
        {
            int available = Math.Max(0, model.FrozenCount - 1);
            while (cachedSegments < available)
            {
                Chunk chunk = chunks.Count > 0 ? chunks[chunks.Count - 1] : null;
                if (chunk == null || cachedSegments == chunk.start + chunk.capacity) chunk = NewChunk(cachedSegments);
                int end = Math.Min(available, chunk.start + chunk.capacity);
                int oldRows = chunk.rows;
                int newRows = end - chunk.start + 1;
                for (int row = oldRows; row < newRows; row++)
                {
                    Pair(model.RowAt(chunk.start + row), out MeshVertex left, out MeshVertex right);
                    chunk.buffer[row * 2] = left;
                    chunk.buffer[row * 2 + 1] = right;
                    if (row == 0) chunk.bounds = new Bounds(left.position, Vector3.zero);
                    chunk.bounds.Encapsulate(left.position);
                    chunk.bounds.Encapsulate(right.position);
                }
                // Append only the newly frozen rows; completed chunks are never uploaded again.
                chunk.mesh.SetVertexBufferData(chunk.buffer, oldRows * 2, oldRows * 2, (newRows - oldRows) * 2,
                    0, MeshUpdateFlags.DontRecalculateBounds);
                chunk.mesh.SetSubMesh(0, new SubMeshDescriptor(0, (newRows - 1) * 6)
                {
                    bounds = chunk.bounds, vertexCount = newRows * 2
                }, MeshUpdateFlags.DontRecalculateBounds);
                chunk.mesh.bounds = chunk.bounds;
                chunk.rows = newRows;
                chunk.uploads++;
                cachedSegments = end;
            }
        }

        private void UpdateActiveMesh()
        {
            activeMesh.Clear();
            if (model.FullyFrozen) return;
            vertices.Clear();
            uvs.Clear();
            colors.Clear();
            triangles.Clear();
            int first = Math.Max(0, model.FrozenCount - 1);
            int end = model.Count + (model.HasLiveHead ? 1 : 0);
            for (int i = first; i < end; i++)
            {
                Pair(model.RowAt(i), out MeshVertex left, out MeshVertex right);
                vertices.Add(left.position);
                vertices.Add(right.position);
                uvs.Add(left.uv);
                uvs.Add(right.uv);
                colors.Add(left.color);
                colors.Add(right.color);
                if (i == first) continue;
                int v = (i - first - 1) * 2;
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v + 2); triangles.Add(v + 1); triangles.Add(v + 3);
            }
            activeMesh.SetVertices(vertices);
            activeMesh.SetUVs(0, uvs);
            activeMesh.SetColors(colors);
            activeMesh.SetTriangles(triangles, 0);
            activeMesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            foreach (Chunk chunk in chunks) if (chunk.mesh != null) Destroy(chunk.mesh);
            if (activeMesh != null) Destroy(activeMesh);
            if (material != null) Destroy(material);
            if (worldRoot != null) Destroy(worldRoot);
        }
    }
}
