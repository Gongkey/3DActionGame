#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NeonArcade
{
    [InitializeOnLoad]
    internal static class GameSelectionEditorPreview
    {
        static GameObject preview;
        static bool refresh = true;
        static bool frame;

        static GameSelectionEditorPreview()
        {
            EditorApplication.update += Update;
            EditorSceneManager.activeSceneChangedInEditMode += (_, __) => refresh = true;
            EditorSceneManager.sceneOpened += (_, __) => refresh = true;
            AssemblyReloadEvents.beforeAssemblyReload += Clear;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                if (state == PlayModeStateChange.EnteredEditMode) refresh = true;
            };
        }

        static void Update()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (refresh)
            {
                refresh = false;
                Clear();
                var scene = SceneManager.GetActiveScene();
                if (scene.path != "Assets/Scenes/MainMenu.unity") return;
                // An editor session open during the menu migration can restore the
                // retired arena from its play-mode backup under the new scene path.
                var roots = scene.GetRootGameObjects();
                if (SceneManager.sceneCount == 1 && !scene.isDirty &&
                    System.Array.Exists(roots, root => root.name == "Game Systems") &&
                    System.Array.Exists(roots, root => root.name == "Speed Pickups") &&
                    !System.Array.Exists(roots, root => root.TryGetComponent<MainMenu>(out _)) &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) != null &&
                    System.IO.File.ReadAllText(scene.path).Contains("Assembly-CSharp::NeonArcade.MainMenu"))
                {
                    EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                    return;
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.TryGetComponent<MainMenu>(out _)) continue;
                    preview=MainMenu.CreateCanvas(true);
                    Canvas.ForceUpdateCanvases();
                    frame = true;
                    EditorApplication.QueuePlayerLoopUpdate();
                    break;
                }
            }
            var view = SceneView.lastActiveSceneView;
            if (!frame || preview == null || view == null) return;
            var rect = (RectTransform)preview.transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            if ((corners[2]-corners[0]).sqrMagnitude < 1) return;
            view.orthographic = true;
            view.LookAtDirect((corners[0]+corners[2])*.5f,Quaternion.identity,
                Mathf.Max(corners[2].y-corners[0].y,(corners[2].x-corners[0].x)/Mathf.Max(.1f,view.camera.aspect))*.58f);
            frame = false;
            view.Repaint();
        }

        static void Clear()
        {
            frame = false;
            if (preview != null) Object.DestroyImmediate(preview);
        }
    }
}
#endif

