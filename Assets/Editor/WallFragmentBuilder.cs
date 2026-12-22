using System;
using System.Collections.Generic;
using Logic.Level.Fragments;
using Logic.Level.InteractableObjects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EditorTools
{
    internal sealed class WallFragmentBuilder : EditorWindow
    {
        // Boundary cells covering less of their cell than this are left out of a clipped shape.
        private const float MinBoundaryCoverage = 0.02f;

        [SerializeField] private bool _useFragmentSize = true;
        [SerializeField] private float _fragmentSize = 0.15f;
        [SerializeField] private Vector2Int _count = new Vector2Int(20, 5);
        [SerializeField] private Vector3 _shapeSize = new Vector3(3f, 0.75f, 0.025f);
        [SerializeField] private Mesh _mesh;
        [SerializeField] private Material _material;
        [SerializeField] private bool _visualDepth;

        [MenuItem("Tools/RADIAL/Wall Fragment Builder")]
        private static void Open()
        {
            GetWindow<WallFragmentBuilder>("Wall Fragment Builder");
        }

        private void OnEnable()
        {
            if (_mesh == null)
                _mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (_material == null)
                _material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Content/Materials/Flat Fragment.mat");
        }

        private void OnGUI()
        {
            _shapeSize = EditorGUILayout.Vector3Field("Shape Width, Height, Depth", _shapeSize);
            _useFragmentSize = EditorGUILayout.Toggle("Use Target Fragment Size", _useFragmentSize);
            if (_useFragmentSize)
                _fragmentSize = EditorGUILayout.FloatField("Target Fragment Size", _fragmentSize);
            else
                _count = EditorGUILayout.Vector2IntField("Columns and Rows", _count);
            _visualDepth = EditorGUILayout.Toggle("Box Visuals (XY Gameplay)", _visualDepth);
            if (!_visualDepth)
                _mesh = (Mesh)EditorGUILayout.ObjectField("Shared Fragment Mesh", _mesh, typeof(Mesh), false);
            else
                EditorGUILayout.HelpBox("Shape Depth controls box thickness. Use a Lit material.", MessageType.Info);
            _material = (Material)EditorGUILayout.ObjectField("Shared Material", _material, typeof(Material), false);

            Vector2Int count = _useFragmentSize && _fragmentSize > 0f
                ? new Vector2Int(Mathf.CeilToInt(_shapeSize.x / _fragmentSize - 0.00001f),
                    Mathf.CeilToInt(_shapeSize.y / _fragmentSize - 0.00001f))
                : _useFragmentSize ? Vector2Int.zero : _count;
            Mesh source = _visualDepth ? Resources.GetBuiltinResource<Mesh>("Cube.fbx") : _mesh;
            string problem = GetInputProblem(count, _shapeSize, 0f, source, _material);
            if (problem != null)
                EditorGUILayout.HelpBox(problem, MessageType.Info);
            else
                EditorGUILayout.LabelField("Cell size: " + (_shapeSize.x / count.x).ToString("F3") + " × " +
                    (_shapeSize.y / count.y).ToString("F3") + " (" + count.x * count.y + " fragments)");

            using (new EditorGUI.DisabledScope(problem != null || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!GUILayout.Button("Create Wall Prefab"))
                    return;

                string path = EditorUtility.SaveFilePanelInProject("Save Fragment Wall", "Fragment Wall", "prefab", "Choose a new prefab path.");
                if (string.IsNullOrEmpty(path))
                    return;

                try
                {
                    Selection.activeObject = _visualDepth
                        ? BuildVolumeWall(path, count, _shapeSize, _material)
                        : BuildPrefab(path, count, _shapeSize, 0f, _mesh, _material);
                }
                catch (Exception exception)
                {
                    EditorUtility.DisplayDialog("Wall Fragment Builder", exception.Message, "OK");
                }
            }
        }

        public static GameObject BuildVolumeWall(string path, Vector2Int count, Vector3 size, Material material)
        {
            // One closed unit box for both the intact wall and all cells. Only the visual Z scale changes.
            return BuildNewPrefab(path, count, size, 0f, Resources.GetBuiltinResource<Mesh>("Cube.fbx"),
                material, null, false, null, gameplayMesh: Resources.GetBuiltinResource<Mesh>("Quad.fbx"));
        }

        public static GameObject BuildPrefab(string path, Vector2Int count, Vector3 size, float gap, Mesh mesh, Material material)
        {
            return BuildMaskedPrefab(path, count, size, gap, mesh, material, null, false);
        }

        public static GameObject BuildMaskedPrefab(string path, Vector2Int count, Vector3 size, float gap,
            Mesh mesh, Material material, Func<int, int, bool> include, bool supportsBalls)
        {
            return BuildNewPrefab(path, count, size, gap, mesh, material, include, supportsBalls, null);
        }

        public static GameObject BuildDiscPrefab(string path, int divisions, float diameter, Mesh quad, Material material, Material intactMaterial)
        {
            return BuildNewPrefab(path, new Vector2Int(divisions, divisions), new Vector3(diameter, diameter, 0.025f),
                0f, quad, material, null, false, intactMaterial);
        }

        // One dynamic Rigidbody on the root. Each fragment owns the box collider that it removes when it detaches.
        // A non-null intactDiscMaterial keeps only the cells that overlap the inscribed disc.
        public static GameObject BuildDynamicPrefab(string path, Vector2Int count, Vector3 size, Mesh quad,
            Material material, Material intactDiscMaterial, float mass)
        {
            if (mass <= 0f)
                throw new ArgumentException("A dynamic shape requires a positive mass.");

            return BuildNewPrefab(path, count, size, 0f, quad, material, null, true, intactDiscMaterial, mass);
        }

        private static GameObject BuildNewPrefab(string path, Vector2Int count, Vector3 size, float gap,
            Mesh mesh, Material material, Func<int, int, bool> include, bool supportsBalls, Material intactDiscMaterial,
            float dynamicMass = 0f, Mesh gameplayMesh = null)
        {
            Validate(path, count, size, gap, mesh, material);
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("Choose an unused prefab path.");

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var wall = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
                SceneManager.MoveGameObjectToScene(wall, preview);
                var obstacle = wall.AddComponent<Obstacle>();
                if (dynamicMass > 0f)
                {
                    var body = wall.AddComponent<Rigidbody>();
                    body.mass = dynamicMass;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX |
                        RigidbodyConstraints.FreezeRotationY;
                }

                var fragmentRoot = new GameObject("Fragments").transform;
                fragmentRoot.SetParent(wall.transform, false);
                return Populate(path, obstacle, fragmentRoot, count, size, gap, mesh, material, include, supportsBalls, intactDiscMaterial,
                    gameplayMesh: gameplayMesh);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        public static GameObject RebuildPrefab(string path, Vector2Int count, Vector3 size,
            Mesh mesh, Material material, Func<int, int, bool> include, bool supportsBalls, Material intactDiscMaterial = null,
            Vector2[] outline = null)
        {
            Validate(path, count, size, 0f, mesh, material);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var obstacle = root.GetComponent<Obstacle>();
                var fragmentRoot = root.transform.Find("Fragments");
                if (obstacle == null || fragmentRoot == null)
                    throw new InvalidOperationException("Expected a generated obstacle prefab with a Fragments root.");

                foreach (Transform piece in fragmentRoot)
                {
                    if (!piece.name.StartsWith("Fragment ", StringComparison.Ordinal) || piece.GetComponent<FragmentView>() == null)
                        throw new InvalidOperationException("The generated fragment hierarchy contains unrelated content.");
                }

                return Populate(path, obstacle, fragmentRoot, count, size, 0f, mesh, material, include, supportsBalls, intactDiscMaterial,
                    outline);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject Populate(string path, Obstacle obstacle, Transform fragmentRoot,
            Vector2Int count, Vector3 size, float gap, Mesh mesh, Material material, Func<int, int, bool> include, bool supportsBalls,
            Material intactDiscMaterial = null, Vector2[] outline = null, Mesh gameplayMesh = null)
        {
            if (outline != null && (outline.Length < 3 || mesh.bounds.size.z > 0.000001f || gap != 0f))
                throw new ArgumentException("A clipping outline requires at least three points, a flat mesh and no gap.");

            var existing = new Dictionary<string, Transform>();
            foreach (Transform child in fragmentRoot)
                existing.Add(child.name, child);

            bool simpleBox = include == null && outline == null && gap == 0f && (mesh == Resources.GetBuiltinResource<Mesh>("Cube.fbx") ||
                mesh == Resources.GetBuiltinResource<Mesh>("Quad.fbx"));
            var meshes = simpleBox ? null : new List<CombineInstance>();
            Vector3 meshSize = mesh.bounds.size;
            var cell = new Vector2(size.x / count.x, size.y / count.y);
            bool flat = meshSize.z < 0.000001f;
            Vector3 scale = new Vector3((cell.x - gap) / meshSize.x, (cell.y - gap) / meshSize.y, flat ? 1f : size.z / meshSize.z);
            float discRadius = size.x * 0.5f;
            // Cells cut by the outline get their own Editor-generated mesh; whole cells keep the shared mesh.
            var boundary = outline != null ? new BoundaryMeshes(path) : null;
            // A dynamic disc rolls on one smooth collider until its first fragment detaches.
            bool smoothDisc = intactDiscMaterial != null && supportsBalls && obstacle.GetComponent<Rigidbody>() != null;

            for (int row = 0; row < count.y; row++)
            {
                for (int column = 0; column < count.x; column++)
                {
                    if (include != null && !include(column, row))
                        continue;

                    var center = new Vector3((column + 0.5f) * cell.x - size.x * 0.5f,
                        (row + 0.5f) * cell.y - size.y * 0.5f, 0f);
                    string name = $"Fragment {row + 1:D2}-{column + 1:D2}";
                    Mesh pieceMesh = mesh;
                    if (outline != null)
                    {
                        List<Vector2> clipped = ClipCell(center, cell, outline);
                        float coverage = PolygonArea(clipped) / (cell.x * cell.y);
                        if (coverage < MinBoundaryCoverage)
                            continue;
                        if (coverage < 0.999f)
                            pieceMesh = boundary.Store(name, clipped, center, scale);
                    }
                    Vector4 circleMask = Vector4.zero;
                    if (intactDiscMaterial != null)
                    {
                        Vector2 closest = new Vector2(Mathf.Max(0f, Mathf.Abs(center.x) - cell.x * 0.5f),
                            Mathf.Max(0f, Mathf.Abs(center.y) - cell.y * 0.5f));
                        if (closest.sqrMagnitude >= discRadius * discRadius)
                            continue;

                        Vector2 furthest = new Vector2(Mathf.Abs(center.x) + cell.x * 0.5f, Mathf.Abs(center.y) + cell.y * 0.5f);
                        if (furthest.sqrMagnitude > discRadius * discRadius)
                            circleMask = new Vector4(center.x, center.y, cell.x, cell.y) / discRadius;
                    }

                    var piece = GetOrCreateFragment(fragmentRoot, existing, name);
                    piece.transform.localPosition = center;
                    piece.transform.localRotation = Quaternion.identity;
                    piece.transform.localScale = scale;
                    var renderer = SetMesh(piece, pieceMesh, material);
                    renderer.enabled = false;
                    var view = piece.GetComponent<FragmentView>();
                    if (view == null)
                        view = piece.AddComponent<FragmentView>();
                    var viewFields = new SerializedObject(view);
                    viewFields.FindProperty("_circleMask").vector4Value = circleMask;
                    viewFields.FindProperty("_gameplayMesh").objectReferenceValue = gameplayMesh;
                    if (supportsBalls)
                    {
                        var support = piece.GetComponent<BoxCollider>();
                        if (support == null)
                            support = piece.AddComponent<BoxCollider>();
                        support.center = mesh.bounds.center;
                        support.size = new Vector3(meshSize.x, meshSize.y, flat ? size.z : meshSize.z);
                        support.enabled = !smoothDisc;
                        viewFields.FindProperty("_attachedSupport").objectReferenceValue = support;
                    }
                    viewFields.ApplyModifiedPropertiesWithoutUndo();

                    meshes?.Add(new CombineInstance
                    {
                        mesh = pieceMesh,
                        transform = Matrix4x4.TRS(piece.transform.localPosition, piece.transform.localRotation, scale)
                    });
                }
            }

            if (meshes != null && meshes.Count == 0)
                throw new InvalidOperationException("The shape mask did not include any cells.");

            foreach (Transform extra in existing.Values)
                DestroyImmediate(extra.gameObject);
            boundary?.RemoveUnused();

            var intact = obstacle.transform.Find("Intact");
            if (intact == null)
            {
                intact = new GameObject("Intact").transform;
                intact.SetParent(obstacle.transform, false);
            }

            intact.localScale = simpleBox
                ? new Vector3(size.x / meshSize.x, size.y / meshSize.y, flat ? 1f : size.z / meshSize.z)
                : Vector3.one;
            var intactRenderer = SetMesh(intact.gameObject, simpleBox ? mesh : BakeIntact(path, mesh, meshes),
                intactDiscMaterial != null ? intactDiscMaterial : material);
            intactRenderer.enabled = true;

            var fields = new SerializedObject(obstacle);
            fields.FindProperty("_fragmentRoot").objectReferenceValue = fragmentRoot;
            fields.FindProperty("_intactRenderer").objectReferenceValue = intactRenderer;
            if (smoothDisc)
            {
                var smooth = obstacle.GetComponent<SphereCollider>();
                if (smooth == null)
                    smooth = obstacle.gameObject.AddComponent<SphereCollider>();
                smooth.center = Vector3.zero;
                smooth.radius = discRadius;
                fields.FindProperty("_intactCollider").objectReferenceValue = smooth;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obstacle.gameObject, path);
            if (prefab == null)
                throw new InvalidOperationException("Unity could not save the obstacle prefab.");

            return prefab;
        }

        private static GameObject GetOrCreateFragment(Transform fragmentRoot, Dictionary<string, Transform> existing, string name)
        {
            if (existing.TryGetValue(name, out Transform transform))
            {
                existing.Remove(name);
                return transform.gameObject;
            }

            var piece = new GameObject(name);
            piece.transform.SetParent(fragmentRoot, false);
            return piece;
        }

        private static MeshRenderer SetMesh(GameObject target, Mesh mesh, Material material)
        {
            var filter = target.GetComponent<MeshFilter>();
            if (filter == null)
                filter = target.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = target.GetComponent<MeshRenderer>();
            if (renderer == null)
                renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static Mesh BakeIntact(string prefabPath, Mesh source, List<CombineInstance> pieces)
        {
            string path = System.IO.Path.ChangeExtension(prefabPath, null) + " Intact.asset";
            // Rewrite an existing asset through the Mesh API so the open Editor also refreshes its GPU copy.
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Mesh combined = existing != null ? existing : new Mesh();
            combined.Clear();
            combined.name = System.IO.Path.GetFileNameWithoutExtension(path);
            combined.indexFormat = CountVertices(pieces) > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            combined.CombineMeshes(pieces.ToArray());

            if (existing == null)
            {
                AssetDatabase.CreateAsset(combined, path);
                return combined;
            }

            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        private static long CountVertices(List<CombineInstance> pieces)
        {
            long count = 0;
            foreach (CombineInstance piece in pieces)
                count += piece.mesh.vertexCount;
            return count;
        }

        // Sutherland-Hodgman clip of one cell rectangle by a convex counter-clockwise outline.
        internal static List<Vector2> ClipCell(Vector3 center, Vector2 cell, Vector2[] outline)
        {
            var polygon = new List<Vector2>
            {
                new Vector2(center.x - cell.x * 0.5f, center.y - cell.y * 0.5f),
                new Vector2(center.x + cell.x * 0.5f, center.y - cell.y * 0.5f),
                new Vector2(center.x + cell.x * 0.5f, center.y + cell.y * 0.5f),
                new Vector2(center.x - cell.x * 0.5f, center.y + cell.y * 0.5f)
            };

            for (int edge = 0; edge < outline.Length && polygon.Count > 0; edge++)
            {
                Vector2 a = outline[edge];
                Vector2 b = outline[(edge + 1) % outline.Length];
                var input = polygon;
                polygon = new List<Vector2>(input.Count + 1);
                for (int i = 0; i < input.Count; i++)
                {
                    Vector2 current = input[i];
                    Vector2 previous = input[(i + input.Count - 1) % input.Count];
                    float currentSide = Cross(b - a, current - a);
                    float previousSide = Cross(b - a, previous - a);
                    if (currentSide >= 0f)
                    {
                        if (previousSide < 0f)
                            polygon.Add(Vector2.Lerp(previous, current, previousSide / (previousSide - currentSide)));
                        polygon.Add(current);
                    }
                    else if (previousSide >= 0f)
                    {
                        polygon.Add(Vector2.Lerp(previous, current, previousSide / (previousSide - currentSide)));
                    }
                }
            }

            return polygon;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static float PolygonArea(List<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Count; i++)
                area += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
            return area * 0.5f;
        }

        // Writes the clipped polygon in the cell's mesh space, wound like Unity's built-in quad.
        private static void FillBoundaryMesh(Mesh target, List<Vector2> polygon, Vector3 center, Vector3 scale)
        {
            var vertices = new Vector3[polygon.Count];
            var normals = new Vector3[polygon.Count];
            var uvs = new Vector2[polygon.Count];
            for (int i = 0; i < polygon.Count; i++)
            {
                var local = new Vector2((polygon[i].x - center.x) / scale.x, (polygon[i].y - center.y) / scale.y);
                vertices[i] = local;
                normals[i] = Vector3.back;
                uvs[i] = local + new Vector2(0.5f, 0.5f);
            }

            var triangles = new int[(polygon.Count - 2) * 3];
            for (int i = 1; i < polygon.Count - 1; i++)
            {
                triangles[(i - 1) * 3] = 0;
                triangles[(i - 1) * 3 + 1] = i + 1;
                triangles[(i - 1) * 3 + 2] = i;
            }

            target.Clear();
            target.vertices = vertices;
            target.normals = normals;
            target.uv = uvs;
            target.triangles = triangles;
            target.RecalculateBounds();
        }

        private sealed class BoundaryMeshes
        {
            private readonly string _path;
            private readonly Dictionary<string, Mesh> _unused = new Dictionary<string, Mesh>();
            // Unity names the main object after the file, so it is reused for the first cell without a stored mesh.
            private Mesh _spare;

            public BoundaryMeshes(string prefabPath)
            {
                _path = System.IO.Path.ChangeExtension(prefabPath, null) + " Boundary.asset";
                _spare = AssetDatabase.LoadMainAssetAtPath(_path) as Mesh;
                foreach (UnityEngine.Object stored in AssetDatabase.LoadAllAssetsAtPath(_path))
                {
                    if (stored is Mesh storedMesh && storedMesh != _spare)
                        _unused[storedMesh.name] = storedMesh;
                }
            }

            public Mesh Store(string name, List<Vector2> polygon, Vector3 center, Vector3 scale)
            {
                bool reused = _unused.TryGetValue(name, out Mesh mesh);
                if (reused)
                {
                    _unused.Remove(name);
                }
                else if (_spare != null)
                {
                    mesh = _spare;
                    _spare = null;
                    reused = true;
                }
                else
                {
                    mesh = new Mesh { name = name };
                }

                FillBoundaryMesh(mesh, polygon, center, scale);
                if (reused)
                    EditorUtility.SetDirty(mesh);
                else if (AssetDatabase.LoadMainAssetAtPath(_path) == null)
                    AssetDatabase.CreateAsset(mesh, _path);
                else
                    AssetDatabase.AddObjectToAsset(mesh, _path);
                return mesh;
            }

            public void RemoveUnused()
            {
                UnityEngine.Object main = AssetDatabase.LoadMainAssetAtPath(_path);
                foreach (Mesh stale in _unused.Values)
                {
                    AssetDatabase.RemoveObjectFromAsset(stale);
                    DestroyImmediate(stale, true);
                }

                if (main != null)
                    AssetDatabase.SaveAssetIfDirty(main);
            }
        }

        private static void Validate(string path, Vector2Int count, Vector3 size, float gap, Mesh mesh, Material material)
        {
            string problem = GetInputProblem(count, size, gap, mesh, material);
            if (problem != null)
                throw new ArgumentException(problem);
            if (EditorApplication.isPlayingOrWillChangePlaymode || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose an asset path under Assets in Edit Mode.");
        }

        private static string GetInputProblem(Vector2Int count, Vector3 size, float gap, Mesh mesh, Material material)
        {
            if (count.x < 1 || count.y < 1 || (long)count.x * count.y > 4096)
                return "Choose positive dimensions for a grid of up to 4096 fragments.";
            if (size.x <= 0f || size.y <= 0f || size.z <= 0f || gap < 0f || gap >= Mathf.Min(size.x / count.x, size.y / count.y))
                return "Shape dimensions must be positive and the gap must be smaller than either cell dimension.";
            if (mesh == null || material == null)
                return "Assign the mesh and material to share among all fragments.";
            if (mesh.subMeshCount != 1)
                return "Use a mesh with one submesh for the shared material.";
            if (mesh.bounds.center.sqrMagnitude > 0.000001f || Mathf.Min(mesh.bounds.size.x, mesh.bounds.size.y) <= 0f)
                return "Use an XY mesh with its pivot at the center of its bounds.";

            return null;
        }
    }
}
