using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Controles de exposición. Va en la escena "Bootstrap".
///   F5  -> reinicia la demo completa (recarga Bootstrap y con ella todas las escenas)
///   Esc -> mantener presionado 2 s para salir (evita cierres accidentales del público)
/// </summary>
public class DemoControls : MonoBehaviour
{
    [SerializeField] private bool hideCursor = true;
    [SerializeField] private float holdToQuitSeconds = 2f;

    private float escHeldTime;

    private void Start()
    {
        if (hideCursor && !Application.isEditor)
        {
            Cursor.visible = false;
        }
    }

    private void Update()
    {
        if (RestartPressed())
        {
            // Modo Single descarga todo y vuelve a cargar Bootstrap, que a su vez recarga las escenas aditivas.
            SceneManager.LoadScene(0, LoadSceneMode.Single);
            return;
        }

        if (EscHeld()) escHeldTime += Time.unscaledDeltaTime;
        else escHeldTime = 0f;

        if (escHeldTime >= holdToQuitSeconds)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    private bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f5Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F5);
#endif
    }

    private bool EscHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.isPressed;
#else
        return Input.GetKey(KeyCode.Escape);
#endif
    }
}
