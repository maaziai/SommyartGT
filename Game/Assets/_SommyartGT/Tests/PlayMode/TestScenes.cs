using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SommyartGT.Tests.PlayMode
{
    /// <summary>
    /// Scene tests load real game scenes. Afterwards the scene is replaced with an empty one so
    /// tests that build their own test ground (driving tests) do not spawn inside a track.
    /// </summary>
    public static class TestScenes
    {
        private static int _count;

        public static IEnumerator Clear()
        {
            Time.timeScale = 1f;
            Scene empty = SceneManager.CreateScene("TestEmpty_" + _count++);
            Scene previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (previous.IsValid()) yield return null;
        }
    }
}
