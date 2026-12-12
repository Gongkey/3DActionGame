using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NeonArcade
{
    public sealed class MainMenu : MonoBehaviour
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartFullscreen()
        {
            var display = Screen.mainWindowDisplayInfo;
            Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
        }
#endif

        void Awake()
        {
            Time.timeScale=1;
            SetCursor(false);
            var cameraObject=new GameObject("Menu camera",typeof(Camera));
            var camera=cameraObject.GetComponent<Camera>();
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            camera.cullingMask=0;
            new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            CreateCanvas(false);
        }

        internal static GameObject CreateCanvas(bool preview)
        {
            var root=new GameObject("Game menu",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            if(preview)root.hideFlags=HideFlags.HideAndDontSave;
            root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scale=root.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1600,900);
            scale.matchWidthOrHeight=.5f;
            GameMenuOptions.BuildPicker(ArcadeMenu.Backdrop("Game Selection",root.transform,1),TMP_Settings.defaultFontAsset);
            return root;
        }

        public static void ExitApplication()
        {
            SetCursor(false);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }

        public static void SetCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
