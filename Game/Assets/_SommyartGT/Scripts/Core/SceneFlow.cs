using SommyartGT.Racing;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SommyartGT.Core
{
    /// <summary>The menu screens the frontend can open on.</summary>
    public enum MenuScreen { Splash, Main, Garage }

    /// <summary>Moves between the frontend and race scenes.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SceneFlow
    {
        public const string MainMenuScene = "MainMenu";

        /// <summary>Which screen the main menu opens on next time it loads.</summary>
        public static MenuScreen NextMenuScreen = MenuScreen.Splash;

        public static void LoadMainMenu() => LoadMainMenu(MenuScreen.Main);

        public static void LoadMainMenu(MenuScreen screen)
        {
            Time.timeScale = 1f;
            NextMenuScreen = screen;
            SceneManager.LoadScene(MainMenuScene);
        }

        public static void LoadRace()
        {
            Time.timeScale = 1f;
            LoadingScreen.Show($"Loading {TrackNames.Display(RaceSession.TrackScene)}...");
            SceneManager.LoadSceneAsync(RaceSession.TrackScene);
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    public static class TrackNames
    {
        public static string Display(string scene)
        {
            foreach (TrackCatalog.Entry e in TrackCatalog.All)
            {
                if (e.scene == scene) return e.name;
            }
            return scene;
        }
    }

    /// <summary>A plain full-screen "Loading..." card that survives the scene change, then removes itself.</summary>
    public class LoadingScreen : MonoBehaviour
    {
        private string _text;
        private int _frames;

        public static void Show(string text)
        {
            var go = new GameObject("LoadingScreen");
            DontDestroyOnLoad(go);
            go.AddComponent<LoadingScreen>()._text = text;
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnLoaded;
        private void OnLoaded(Scene s, LoadSceneMode m) => _frames = 2;

        private void Update()
        {
            if (_frames > 0 && --_frames == 0) Destroy(gameObject);
        }

        private void OnGUI()
        {
            GUI.depth = -1000;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.blackTexture);
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(Screen.height * 0.04f),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
            };
            style.normal.textColor = new Color(0.9f, 0.9f, 0.92f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), _text, style);
        }
    }
}
