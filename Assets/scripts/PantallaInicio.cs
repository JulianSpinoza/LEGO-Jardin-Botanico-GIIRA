using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PantallaInicio : MonoBehaviour
{
    public Button entrar;
    public TMP_Text etiqueta;
    public AudioSource musica;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        entrar.Select();
        entrar.onClick.AddListener(Entrar);
    }

    private void Entrar()
    {
        if (!entrar.interactable) return;
        entrar.interactable = false;
        etiqueta.text = "Cargando…";
        DontDestroyOnLoad(musica.gameObject);
        if (!musica.isPlaying) musica.Play();
        SceneManager.LoadSceneAsync("Menu_Base_Scene");
    }
}
