using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InteraccionNPC : MonoBehaviour
{
    [Header("Interfaz")]
    public GameObject panelMisiones;

    [Header("Configuración del jugador")]
    public MonoBehaviour scriptDeMovimiento;
    public MonoBehaviour scriptDeCamara;

    private bool jugadorEnZona;
    private bool menuAbierto;
    private bool restaurarMovimiento;
    private bool restaurarCamara;
    private bool cursorVisible;
    private CursorLockMode modoCursor;
    private GameObject aviso;

    private void Start()
    {
        if (!panelMisiones) return;
        Canvas canvas = panelMisiones.GetComponentInParent<Canvas>(true);
        if (!canvas) return;
        var fondo = new GameObject("Aviso de Brickstein", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)fondo.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
        rect.sizeDelta = new Vector2(460f, 60f);
        rect.anchoredPosition = new Vector2(0f, 105f);
        var imagen = fondo.GetComponent<Image>();
        imagen.color = new Color32(16, 47, 40, 238);
        imagen.raycastTarget = false;

        var texto = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        texto.rectTransform.SetParent(rect, false);
        texto.rectTransform.anchorMin = Vector2.zero;
        texto.rectTransform.anchorMax = Vector2.one;
        texto.rectTransform.offsetMin = new Vector2(10, 4);
        texto.rectTransform.offsetMax = new Vector2(-10, -4);
        texto.text = "[E] Hablar con Brickstein";
        texto.alignment = TextAlignmentOptions.Center;
        texto.fontSize = 27f;
        texto.color = new Color32(255, 253, 242, 255);
        texto.raycastTarget = false;
        aviso = fondo;
        aviso.SetActive(false);
    }

    private void Update()
    {
        bool puedeHablar = jugadorEnZona && !menuAbierto && !FlorDelJardin.TienePrioridad;
        if (aviso) aviso.SetActive(puedeHablar);
        if (puedeHablar && Input.GetKeyDown(KeyCode.E)) AbrirMenu();
        if (menuAbierto && Input.GetKeyDown(KeyCode.Escape)) CerrarMenu();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        jugadorEnZona = true;
        if (!scriptDeMovimiento) scriptDeMovimiento = other.GetComponent<movimientoPersonaje>();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        jugadorEnZona = false;
        if (menuAbierto) CerrarMenu();
    }

    public void AbrirMenu()
    {
        if (menuAbierto || !panelMisiones) return;
        if (UnityEngine.EventSystems.EventSystem.current == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));

        if (!scriptDeMovimiento)
        {
            var jugador = GameObject.FindWithTag("Player");
            if (jugador) scriptDeMovimiento = jugador.GetComponent<movimientoPersonaje>();
        }
        if (!scriptDeCamara && Camera.main)
        {
            if (Camera.main.TryGetComponent(out CamaraTraslacion alternativa) && alternativa.enabled)
                scriptDeCamara = alternativa;
            else
                scriptDeCamara = Camera.main.GetComponent<miradaCamera>();
        }

        modoCursor = Cursor.lockState;
        cursorVisible = Cursor.visible;
        restaurarMovimiento = scriptDeMovimiento && scriptDeMovimiento.enabled;
        restaurarCamara = scriptDeCamara && scriptDeCamara.enabled;
        if (restaurarMovimiento)
        {
            scriptDeMovimiento.enabled = false;
            if (scriptDeMovimiento.TryGetComponent(out Rigidbody cuerpo))
                cuerpo.linearVelocity = Vector3.up * cuerpo.linearVelocity.y;
        }
        if (restaurarCamara) scriptDeCamara.enabled = false;

        menuAbierto = true;
        panelMisiones.SetActive(true);
        if (aviso) aviso.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CerrarMenu()
    {
        if (!menuAbierto) return;
        menuAbierto = false;
        panelMisiones.SetActive(false);
        if (restaurarMovimiento && scriptDeMovimiento) scriptDeMovimiento.enabled = true;
        if (restaurarCamara && scriptDeCamara) scriptDeCamara.enabled = true;
        Cursor.lockState = modoCursor;
        Cursor.visible = cursorVisible;
    }

    private void OnDestroy()
    {
        if (aviso) Destroy(aviso);
    }
}
