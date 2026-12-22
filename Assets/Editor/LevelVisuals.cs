using System;
using System.Collections.Generic;
using System.Linq;
using Logic.Level.Fragments;
using UnityEditor;
using UnityEngine;

namespace EditorTools
{
    internal static class LevelVisuals
    {
        private const string Folder = "Assets/Content/Models/";
        private const string Prefabs = "Assets/Content/Prefabs/";
        private const string Materials = "Assets/Content/Materials/";

        private static Mesh Save(string name, Mesh mesh)
        {
            string path = Folder + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        private static void Set(Transform t, Mesh mesh, Material mat)
        {
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = false;
        }

        private static Material Surface(string name, Color tint, Color cut, float lift, bool fabric = false)
        {
            var path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material,path);
            }
            material.shader = Shader.Find("Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor",tint);
            material.SetFloat("_Smoothness",.18f);
            material.SetFloat("_Metallic",0f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        [MenuItem("Tools/RADIAL/Bake Main Obstacle Visuals")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
            if (!AssetDatabase.IsValidFolder("Assets/Content/Models")) AssetDatabase.CreateFolder("Assets/Content","Models");
            var porcelain = Surface("Porcelain", Color.white, Color.white,.52f);
            var pearl = Surface("Pearl", Color.white, Color.white,.45f);
            var dark = Surface("Slate", new Color(.21f,.32f,.43f), new Color(.11f,.19f,.29f),.54f);
            Surface("Canopy",Color.white,Color.white,.36f,true);
            Save("Balloon", BalloonMesh.Create());

            foreach (string name in new[] {"Wall Square","Wall Triangle","Bracket Cup","Bracket Box","Ball Small","Ball Large"})
                BakeObstacle(name, name.StartsWith("Ball") ? pearl : porcelain);
            using var block = new PrefabUtility.EditPrefabContentsScope(Prefabs + "Blocks/Moving Walls Block.prefab");
            var panels = block.prefabContentsRoot.GetComponentsInChildren<MeshFilter>()
                .Where(f => f.name == "Flat Surface").ToArray();
            Vector3 scale = panels.First().transform.localScale;
            var body = Save("Moving Panel",ObstacleMesh.Extrude(ObstacleMesh.Rectangle(scale),scale,.24f,.052f));
            foreach (var panel in panels) Set(panel.transform,body,dark);
        }

        private static void BakeObstacle(string name, Material material)
        {
            string path = Prefabs + "Obstacles/Reference/" + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var cells = root.transform.Find("Fragments");
                var intact = root.transform.Find("Intact");
                Vector3 size = intact.localScale;
                bool ball = name.StartsWith("Ball");
                var circle = ObstacleMesh.Circle(size.x * .5f);
                List<Vector2> outline = name switch
                {
                    "Wall Triangle" => new() { new(-.415f,-.375f),new(.415f,0),new(-.415f,.375f) },
                    "Bracket Cup" or "Bracket Box" => ObstacleMesh.Bracket(cells),
                    _ when ball => circle.ToList(),
                    _ => ObstacleMesh.Rectangle(size)
                };
                Mesh shell = ball ? UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Sphere.fbx"))
                    : ObstacleMesh.Extrude(outline,size,.18f,
                        name=="Bracket Box" ? .012f : .018f);
                if (ball)
                {
                    // Keep the authored unit Z scale and smooth root collider.
                    float diameter = shell.bounds.size.x;
                    shell.vertices = shell.vertices.Select(v => new Vector3(v.x,v.y,v.z*size.x) / diameter).ToArray();
                    shell.normals = shell.normals.Select(v => new Vector3(v.x,v.y,v.z/size.x).normalized).ToArray();
                    shell.RecalculateBounds();
                }
                Set(intact, Save(name+" Shell",shell),material);
                Mesh shared = null;
                foreach (Transform cell in cells)
                {
                    var view = cell.GetComponent<FragmentView>();
                    Mesh original = view.GameplayMesh;
                    var fields = new SerializedObject(view);
                    fields.FindProperty("_gameplayMesh").objectReferenceValue = original;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    Vector3 scale = cell.localScale;
                    float bevel = Mathf.Min(scale.x,scale.y)*.114f;
                    float depth = Mathf.Min(.18f,scale.x*1.37f);
                    List<Vector2> boundary = null;
                    if (ball && ((Vector2)cell.localPosition).magnitude + ((Vector2)scale).magnitude*.5f > size.x*.5f)
                    {
                        boundary = WallFragmentBuilder.ClipCell(cell.localPosition,scale,circle)
                            .Select(v => v-(Vector2)cell.localPosition).ToList();
                    }
                    else if (original != Resources.GetBuiltinResource<Mesh>("Quad.fbx"))
                        boundary = original.vertices.Select(v => (Vector2)Vector3.Scale(v,scale)).ToList();

                    Mesh visual;
                    if (boundary != null)
                    {
                        visual = Save(name+" "+cell.name,ObstacleMesh.Extrude(boundary,scale,depth,bevel));
                    }
                    else
                    {
                        if (!shared) shared = Save(name+" Cell",ObstacleMesh.Extrude(ObstacleMesh.Rectangle(scale),scale,depth,bevel));
                        visual = shared;
                    }
                    Set(cell,visual,material);
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new InvalidOperationException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
