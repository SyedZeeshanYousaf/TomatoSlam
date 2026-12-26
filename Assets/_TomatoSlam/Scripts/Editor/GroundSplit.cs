using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TomatoSlam.EditorTools
{
    /// <summary>
    /// Arena: moves the street ground out of the merged environment mesh into its own object ("Street Ground")
    /// with its own material (Art/Materials/Ground_Street.mat), so its colour can be set by hand.
    /// The street still turns red during a round (TomatoFlood fades this material's colour to red).
    /// </summary>
    public static class GroundSplit
    {
        const string ScenePath = "Assets/_TomatoSlam/Scenes/Arena.unity";
        const string MatPath = "Assets/_TomatoSlam/Art/Materials/Ground_Street.mat";
        const string PaletteMatPath = "Assets/_TomatoSlam/Art/Materials/Environment_Palette.mat";
        const string GroundMeshPath = "Assets/_TomatoSlam/Art/Meshes/Arena_Ground.asset";
        const string ObjectName = "Street Ground";

        public static string Run(bool force = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "SKIPPED: Unity is in Play mode";
            var sc = SceneManager.GetSceneByPath(ScenePath);
            if (sc.isLoaded && sc.isDirty && !force) return "SKIPPED: Arena is open with unsaved changes (save it, then run again)";
            bool opened = false;
            if (!sc.isLoaded) { sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
            string result;
            try { result = Split(sc); }
            finally { if (opened) EditorSceneManager.CloseScene(sc, true); }
            return result;
        }

        static string Split(Scene sc)
        {
            MeshFilter mf = null; Transform existing = null;
            global::TomatoSlam.TomatoFlood flood = null;
            foreach (var r in sc.GetRootGameObjects())
            {
                if (flood == null) flood = r.GetComponentInChildren<global::TomatoSlam.TomatoFlood>(true);
                foreach (var f in r.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.gameObject.name == "Environment_Merged") mf = f;
                    if (f.gameObject.name == ObjectName) existing = f.transform;
                }
            }
            if (mf == null || flood == null) return "ERROR: Environment_Merged or TomatoFlood not found in Arena";
            if (existing != null) return "already split: '" + ObjectName + "' exists (nothing changed)";

            var src = mf.sharedMesh;
            if (src == null) return "ERROR: Environment_Merged has no mesh";
            if (!src.isReadable) return "ERROR: environment mesh is not readable";
            if (src.subMeshCount != 1) return "ERROR: environment mesh has " + src.subMeshCount + " submeshes (expected 1)";

            var soFlood = new SerializedObject(flood);
            var slotsProp = soFlood.FindProperty("streetSlots");
            if (slotsProp == null || slotsProp.arraySize == 0) return "ERROR: TomatoFlood has no street slots";
            int cobble = slotsProp.GetArrayElementAtIndex(0).intValue;
            var pal = mf.GetComponent<global::TomatoSlam.PaletteRenderer>();
            Color cobbleColor = pal != null ? pal.GetColor(cobble) : new Color(0.8f, 0.7f, 0.54f, 0.15f);

            var verts = new List<Vector3>(); src.GetVertices(verts);
            var normals = new List<Vector3>(); src.GetNormals(normals);
            var uvs = new List<Vector2>(); src.GetUVs(0, uvs);
            var tris = new List<int>(); src.GetTriangles(tris, 0);
            if (uvs.Count != verts.Count) return "ERROR: mesh has no UVs";
            Vector2 target = global::TomatoSlam.PaletteRenderer.SlotUV(cobble);

            var groundTris = new List<int>(); var restTris = new List<int>();
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                bool g = (uvs[a] - target).sqrMagnitude < 0.0004f && (uvs[b] - target).sqrMagnitude < 0.0004f && (uvs[c] - target).sqrMagnitude < 0.0004f;
                var list = g ? groundTris : restTris;
                list.Add(a); list.Add(b); list.Add(c);
            }
            if (groundTris.Count == 0) return "ERROR: no ground triangles found for palette slot " + cobble;
            if (restTris.Count == 0) return "ERROR: everything is ground, aborting";

            var groundMesh = Subset("Arena_Ground", verts, normals, uvs, groundTris);
            var restMesh = Subset(src.name, verts, normals, uvs, restTris);
            AssetDatabase.DeleteAsset(GroundMeshPath);
            AssetDatabase.CreateAsset(groundMesh, GroundMeshPath);
            EditorUtility.CopySerialized(restMesh, src);   // the environment mesh keeps its asset (and references)
            Object.DestroyImmediate(restMesh);
            EditorUtility.SetDirty(src);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Ground_Street" };
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetColor("_BaseColor", new Color(cobbleColor.r, cobbleColor.g, cobbleColor.b, 1f));
            mat.SetFloat("_Smoothness", cobbleColor.a);
            var palMat = AssetDatabase.LoadAssetAtPath<Material>(PaletteMatPath);
            if (palMat != null && palMat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", palMat.GetFloat("_Metallic"));
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            var go = new GameObject(ObjectName);
            SceneManager.MoveGameObjectToScene(go, sc);
            go.transform.SetParent(mf.transform.parent, false);
            go.layer = mf.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(mf.gameObject));
            go.transform.SetSiblingIndex(mf.transform.GetSiblingIndex() + 1);

            soFlood.FindProperty("groundRenderer").objectReferenceValue = mr;
            slotsProp.DeleteArrayElementAtIndex(0);   // the cobble slot is no longer part of the palette mesh
            soFlood.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(sc);
            bool saved = EditorSceneManager.SaveScene(sc);
            return $"ground split: {groundTris.Count / 3} ground triangles -> '{ObjectName}' ({groundMesh.vertexCount} verts), environment keeps {restTris.Count / 3} triangles ({src.vertexCount} verts); material Ground_Street colour {cobbleColor}; scene saved = {saved}";
        }

        static Mesh Subset(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var map = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var ni = new List<int>();
            foreach (int idx in tris)
            {
                if (!map.TryGetValue(idx, out int m))
                {
                    m = nv.Count; map[idx] = m;
                    nv.Add(v[idx]); nn.Add(n.Count == v.Count ? n[idx] : Vector3.up); nuv.Add(uv[idx]);
                }
                ni.Add(m);
            }
            var mesh = new Mesh { name = name };
            if (nv.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(nv); mesh.SetNormals(nn); mesh.SetUVs(0, nuv); mesh.SetTriangles(ni, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
