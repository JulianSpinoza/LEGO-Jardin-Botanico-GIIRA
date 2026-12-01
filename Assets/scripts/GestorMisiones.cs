using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GestorMisiones : MonoBehaviour
{
    public InteraccionNPC npcReferencia;

    private enum Pagina { Principal, Misiones, Audio, Calidad, Controles }
    private Pagina pagina;
    private readonly Image[] iconos = new Image[5];
    private readonly Sprite[] simbolos = new Sprite[20];
    // Primera celda de cada página en el atlas, en el orden de Pagina.
    private static readonly int[] inicioIconos = { 0, 5, 10, 14, 16 };
    private TMP_Text titulo;
    private TMP_Text etiquetaVolver;
    private readonly Button[] botones = new Button[5];
    private readonly TMP_Text[] etiquetas = new TMP_Text[5];
    private static readonly string[] principal = { "Misiones", "Audio", "Calidad gráfica", "Controles", "Salir del juego" };
    private static readonly string[] controles = { "Original", "WASD", "Flechas" };
    public static int Esquema { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CargarAjustes()
    {
        Esquema = Mathf.Clamp(PlayerPrefs.GetInt("Jardin.Controles", 0), 0, controles.Length - 1);
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat("Jardin.Volumen", AudioListener.volume));
        if (PlayerPrefs.HasKey("Jardin.Calidad"))
            QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt("Jardin.Calidad"), 0, QualitySettings.names.Length - 1));
    }

    private void Awake()
    {
        Transform panel = transform.Find("PanelPrincipal");
        if (panel == null) return; // El prefab conserva una copia anterior del menú.
        titulo = panel.Find("Encabezado/Titulo").GetComponent<TMP_Text>();
        Button volver = panel.Find("BotonCerrar").GetComponent<Button>();
        etiquetaVolver = volver.GetComponentInChildren<TMP_Text>(true);
        Texture2D atlas = Resources.Load<Texture2D>("IconosMenuJardin");
        for (int i = 0; i < simbolos.Length; i++)
        {
            Rect celda = new Rect((i % 8) * 64, atlas.height - (1 + i / 8) * 64, 64, 64);
            simbolos[i] = Sprite.Create(atlas, celda, new Vector2(0.5f, 0.5f));
        }
        var regreso = new GameObject("IconoVolver", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        regreso.rectTransform.SetParent(volver.transform, false);
        regreso.rectTransform.anchorMin = regreso.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        regreso.rectTransform.sizeDelta = new Vector2(32f, 32f);
        regreso.rectTransform.anchoredPosition = new Vector2(24f, 0f);
        regreso.sprite = simbolos[19];
        regreso.raycastTarget = false;
        etiquetaVolver.margin += new Vector4(40f, 0f, 0f, 0f);
        volver.onClick = new Button.ButtonClickedEvent();
        volver.onClick.AddListener(Volver);

        for (int i = 0; i < botones.Length; i++)
        {
            int indice = i;
            Transform fila = panel.Find("ContenedorMisiones/BotonMision" + (i + 1));
            iconos[i] = fila.Find("Icono").GetComponent<Image>();
            iconos[i].type = Image.Type.Simple;
            iconos[i].preserveAspect = true;
            iconos[i].color = Color.white;
            iconos[i].raycastTarget = false;
            botones[i] = fila.GetComponent<Button>();
            etiquetas[i] = fila.Find("NombreMision").GetComponent<TMP_Text>();
            fila.Find("EstadoMision").gameObject.SetActive(false);
            fila.Find("IconoCandado").gameObject.SetActive(false);
            botones[i].onClick = new Button.ButtonClickedEvent();
            botones[i].onClick.AddListener(() => Pulsar(indice));
        }
    }

    private void OnDestroy()
    {
        foreach (Sprite simbolo in simbolos)
            if (simbolo != null) Destroy(simbolo);
    }

    private void OnEnable()
    {
        if (titulo != null) Mostrar(Pagina.Principal);
    }

    private void Mostrar(Pagina destino)
    {
        pagina = destino;
        etiquetaVolver.text = destino == Pagina.Principal ? "Volver al jardín" : "Volver";
        switch (destino)
        {
            case Pagina.Principal:
                AjustarFilas("Menú principal", principal);
                break;
            case Pagina.Misiones:
                AjustarFilas("Misiones del jardín", "Misión 1", "Misión 2", "Misión 3", "Misión 4", "Misión 5");
                break;
            case Pagina.Audio:
                AjustarFilas("Volumen: " + Mathf.RoundToInt(AudioListener.volume * 100) + "%",
                    "Bajar volumen", "Subir volumen", "Silenciar", "Volumen máximo");
                break;
            case Pagina.Calidad:
                AjustarFilas("Calidad: " + QualitySettings.names[QualitySettings.GetQualityLevel()],
                    "Bajar calidad", "Subir calidad");
                break;
            case Pagina.Controles:
                AjustarFilas("Movimiento: " + controles[Esquema], controles);
                break;
        }
    }

    private void AjustarFilas(string encabezado, params string[] opciones)
    {
        titulo.text = encabezado;
        for (int i = 0; i < botones.Length; i++)
        {
            botones[i].gameObject.SetActive(i < opciones.Length);
            if (i < opciones.Length)
            {
                etiquetas[i].text = opciones[i];
                iconos[i].sprite = simbolos[inicioIconos[(int)pagina] + i];
            }
        }
    }

    private void Pulsar(int indice)
    {
        switch (pagina)
        {
            case Pagina.Principal:
                if (indice == 4)
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    return;
                }
                Pagina[] destinos = { Pagina.Misiones, Pagina.Audio, Pagina.Calidad, Pagina.Controles };
                Mostrar(destinos[indice]);
                return;
            case Pagina.Misiones:
                SeleccionarMision(indice + 1);
                return;
            case Pagina.Audio:
                float[] volumenes = { AudioListener.volume - 0.1f, AudioListener.volume + 0.1f, 0f, 1f };
                AudioListener.volume = Mathf.Clamp01(volumenes[indice]);
                PlayerPrefs.SetFloat("Jardin.Volumen", AudioListener.volume);
                break;
            case Pagina.Calidad:
                int nivel = Mathf.Clamp(QualitySettings.GetQualityLevel() + (indice == 0 ? -1 : 1),
                    0, QualitySettings.names.Length - 1);
                QualitySettings.SetQualityLevel(nivel);
                PlayerPrefs.SetInt("Jardin.Calidad", nivel);
                break;
            case Pagina.Controles:
                Esquema = indice;
                PlayerPrefs.SetInt("Jardin.Controles", indice);
                break;
        }
        PlayerPrefs.Save();
        Mostrar(pagina);
    }

    private void Volver()
    {
        if (pagina == Pagina.Principal) npcReferencia.CerrarMenu();
        else Mostrar(Pagina.Principal);
    }

    public void SeleccionarMision(int idMision)
    {
        Debug.Log("Se ha seleccionado la misión educativa número: " + idMision);
        npcReferencia.CerrarMenu();
    }
}
