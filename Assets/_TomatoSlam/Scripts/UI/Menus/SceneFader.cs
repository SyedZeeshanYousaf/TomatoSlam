using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>
    /// Quick fade to a warm colour between the menu scenes. Made from the saved prefab
    /// Assets/_TomatoSlam/Resources/Prefabs/Scene Fader.prefab (open it to change the colour).
    /// </summary>
    public class SceneFader : MonoBehaviour
    {
        public const string PrefabPath = "Assets/_TomatoSlam/Resources/Prefabs/Scene Fader.prefab";
        static SceneFader current;
        [Tooltip("The full-screen fade image (its colour is the fade colour; alpha is animated).")]
        [SerializeField] Image image;

        /// <summary>Fades out, loads the scene, fades back in.</summary>
        public static void Go(string scene)
        {
            if (current != null) return; // already switching
            var prefab = Resources.Load<SceneFader>("Prefabs/Scene Fader");
            current = prefab != null ? Instantiate(prefab) : new GameObject().AddComponent<SceneFader>(); // prefab missing: builds itself
            current.name = "[Scene Fader]";
            DontDestroyOnLoad(current.gameObject);
            current.StartCoroutine(current.Run(scene));
        }

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("Fade Canvas", 900);
            canvas.transform.SetParent(transform, false);
            image = UIFactory.Stretch("Fade", canvas.transform).gameObject.AddComponent<Image>();
            image.color = new Color(0.24f, 0.11f, 0.04f, 0f);
            image.raycastTarget = true;
        }

#if UNITY_EDITOR
        /// <summary>Saves the fader (canvas + fade image) as the prefab above, so it is a real asset you can edit.</summary>
        public static void SaveAsPrefab()
        {
            bool hadEventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null;
            var go = new GameObject("Scene Fader");
            go.AddComponent<SceneFader>().Build();
            if (!hadEventSystem) // don't leave an EventSystem behind in the open scene
            {
                var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
                if (es != null) DestroyImmediate(es.gameObject);
            }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
            UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            DestroyImmediate(go);
        }
#endif

        IEnumerator Run(string scene)
        {
            if (image == null) Build();
            SetAlpha(0f);

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f) { SetAlpha(t); yield return null; }
            SetAlpha(1f);
            var op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone) yield return null;
            yield return null;
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.3f) { SetAlpha(t); yield return null; }
            current = null;
            Destroy(gameObject);
        }

        void SetAlpha(float a)
        {
            var c = image.color;
            c.a = Mathf.SmoothStep(0f, 1f, a);
            image.color = c;
        }
    }
}
