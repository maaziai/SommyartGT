using UnityEngine;
using UnityEngine.SceneManagement;

namespace SommyartGT.Core
{
    /// <summary>
    /// Lives in the Bootstrap scene and loads the first playable scene.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        [SerializeField] private string sceneToLoad = "Sandbox_Test";

        private void Start()
        {
            SceneManager.LoadScene(sceneToLoad);
        }
    }
}
