using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class FlorDelJardin : MonoBehaviour
{
    private const float Alcance = 1.85f;
    private static FlorDelJardin florActual;
    private Transform jugador;
    private Canvas canvas;
    private GameObject aviso;
    private GameObject ficha;
    private TextMeshPro referencia;

    public static bool TienePrioridad => florActual && florActual.CercaDelJugador();

    public static bool Señalar()
    {
        if (!florActual) return false;
        florActual.referencia.gameObject.SetActive(true);
        return true;
    }

    public void Configurar(string leccion)
    {
        florActual = this;
        var superficie = new GameObject("Lectura de la flor", typeof(Canvas), typeof(CanvasScaler));
        superficie.transform.SetParent(transform, false);
        canvas = superficie.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        var escala = superficie.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1280, 720);

        aviso = Panel(new Vector2(.5f, 0f), new Vector2(0, 102), new Vector2(675, 112),
            "<color=#FFE59E>Profesor Brickstein</color>\nLa flor que germinó en el jardín creció de la semilla que encontraste.\n[E] Leer ficha botánica", 20);
        ficha = Panel(new Vector2(.5f, .5f), Vector2.zero, new Vector2(675, 345),
            "<size=31><color=#FFE59E>De semilla a plántula</color></size>\n\n" +
            leccion + "\n\n<size=18>[E] Cerrar</size>", 23);
        canvas.enabled = false;
        ficha.SetActive(false);

        var rótulo = new GameObject("Señal de la jardinera", typeof(RectTransform), typeof(TextMeshPro));
        rótulo.transform.SetParent(transform, false);
        rótulo.transform.localPosition = Vector3.up * 1.95f;
        referencia = rótulo.GetComponent<TextMeshPro>();
        referencia.text = "Jardinera de la Semilla del Saber";
        referencia.fontSize = 3.45f;
        referencia.color = new Color32(255, 231, 155, 255);
        referencia.fontStyle = FontStyles.Bold;
        referencia.alignment = TextAlignmentOptions.Center;
        referencia.rectTransform.sizeDelta = new Vector2(5.4f, .55f);
        rótulo.SetActive(false);
    }

    private void Update()
    {
        if (!jugador)
        {
            var avatar = GameObject.FindGameObjectWithTag("Player");
            if (avatar) jugador = avatar.transform;
        }
        bool cerca = CercaDelJugador();
        canvas.enabled = cerca;
        if (referencia.gameObject.activeSelf)
        {
            if (cerca) referencia.gameObject.SetActive(false);
            else if (Camera.main) referencia.transform.rotation = Camera.main.transform.rotation;
        }
        if (!cerca)
        {
            ficha.SetActive(false);
            return;
        }
        if (Input.GetKeyDown(KeyCode.E)) ficha.SetActive(!ficha.activeSelf);
        aviso.SetActive(!ficha.activeSelf);
    }

    private bool CercaDelJugador()
        => jugador && (jugador.position - transform.position).sqrMagnitude < Alcance * Alcance;

    private GameObject Panel(Vector2 ancla, Vector2 posicion, Vector2 tamaño, string contenido, float talla)
    {
        var panel = new GameObject("Panel botánico", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = ancla;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamaño;
        var fondo = panel.GetComponent<Image>();
        fondo.color = new Color32(16, 47, 40, 244);
        fondo.raycastTarget = false;
        var texto = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        texto.rectTransform.SetParent(rect, false);
        texto.rectTransform.anchorMin = Vector2.zero;
        texto.rectTransform.anchorMax = Vector2.one;
        texto.rectTransform.offsetMin = new Vector2(26, 10);
        texto.rectTransform.offsetMax = new Vector2(-26, -10);
        texto.text = contenido;
        texto.fontSize = talla;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = new Color32(255, 253, 242, 255);
        texto.raycastTarget = false;
        return panel;
    }

    private void OnDestroy()
    {
        if (florActual == this) florActual = null;
    }
}
