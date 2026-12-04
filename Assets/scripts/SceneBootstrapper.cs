using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Va en la escena "Bootstrap" (índice 0 del Scene List).
/// Carga de forma aditiva las escenas que indiques en el Inspector
/// y marca como activa la que define iluminación, skybox y niebla.
/// </summary>
public class SceneBootstrapper : MonoBehaviour
{
    [Tooltip("Nombres exactos de las escenas a cargar, en orden (deben estar en Build Profiles > Scene List).")]
    [SerializeField] private List<string> scenesToLoad = new List<string>();

    [Tooltip("Escena cuya iluminación, skybox y niebla se usarán. Normalmente la del escenario principal.")]
    [SerializeField] private string activeScene = "";

    [Tooltip("Opcional: objeto de pantalla de carga que se oculta al terminar.")]
    [SerializeField] private GameObject loadingScreen;

    private IEnumerator Start()
    {
        if (loadingScreen != null) loadingScreen.SetActive(true);

        foreach (string sceneName in scenesToLoad)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) continue;

            // Evita duplicados si en el Editor ya tienes la escena abierta al dar Play.
            if (SceneManager.GetSceneByName(sceneName).isLoaded) continue;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (op == null)
            {
                Debug.LogError($"[Bootstrap] No se pudo cargar '{sceneName}'. ¿Está en el Scene List?");
                continue;
            }
            while (!op.isDone) yield return null;
        }

        if (!string.IsNullOrWhiteSpace(activeScene))
        {
            Scene scene = SceneManager.GetSceneByName(activeScene);
            if (scene.IsValid() && scene.isLoaded)
                SceneManager.SetActiveScene(scene);
            else
                Debug.LogWarning($"[Bootstrap] La escena activa '{activeScene}' no está cargada.");
        }

        if (loadingScreen != null) loadingScreen.SetActive(false);
    }
}
