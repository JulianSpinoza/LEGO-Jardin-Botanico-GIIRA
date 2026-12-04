using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class GestorMisiones : MonoBehaviour
{
    public InteraccionNPC npcReferencia;

    private enum Pagina { Principal, Misiones, Audio, Calidad, Controles, Conversacion, Pistas }
    private const string PrimerNivel = "First_Level";
    private bool cargandoNivel;
    private Pagina pagina;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CompletarJardin()
    {
        if (SceneManager.GetActiveScene().name != "Menu_Base_Scene") return;
        foreach (string nombre in new[] { "Menu_Playable_Scene", "Menu_Interactive_Scene" })
            if (!SceneManager.GetSceneByName(nombre).isLoaded)
                SceneManager.LoadSceneAsync(nombre, LoadSceneMode.Additive);
    }

    private readonly Image[] iconos = new Image[5];
    private readonly Sprite[] simbolos = new Sprite[20];
    // Primera celda de cada página en el atlas, en el orden de Pagina.
    private static readonly int[] inicioIconos = { 0, 5, 10, 14, 16 };
    private TMP_Text titulo;
    private TMP_Text etiquetaVolver;
    private TMP_Text dialogo;
    private RectTransform filas;
    private Vector2 posicionFilas;
    private static readonly int[] IconosConversacion = { 5, 0, 3 };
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
        filas = (RectTransform)panel.Find("ContenedorMisiones");
        posicionFilas = filas.anchoredPosition;
        CrearDialogo(panel);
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

    private void CrearDialogo(Transform panel)
    {
        var objeto = new GameObject("Diálogo de Brickstein", typeof(RectTransform), typeof(TextMeshProUGUI));
        objeto.transform.SetParent(panel, false);
        dialogo = objeto.GetComponent<TextMeshProUGUI>();
        RectTransform rect = dialogo.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -143f);
        rect.sizeDelta = new Vector2(-112f, 147f);
        dialogo.font = titulo.font;
        dialogo.fontSize = 29f;
        dialogo.alignment = TextAlignmentOptions.MidlineLeft;
        dialogo.color = new Color32(255, 253, 242, 255);
        dialogo.raycastTarget = false;
    }

    private void OnDestroy()
    {
        foreach (Sprite simbolo in simbolos)
            if (simbolo != null) Destroy(simbolo);
    }

    private void OnEnable()
    {
        if (titulo != null) Mostrar(Pagina.Conversacion);
    }

    private void Mostrar(Pagina destino)
    {
        pagina = destino;
        bool conversando = destino == Pagina.Conversacion || destino == Pagina.Pistas;
        dialogo.gameObject.SetActive(conversando);
        filas.anchoredPosition = posicionFilas + (conversando ? Vector2.down * 121f : Vector2.zero);
        etiquetaVolver.text = destino == Pagina.Conversacion ? "Volver al jardín" : "Volver";
        switch (destino)
        {
            case Pagina.Conversacion:
                bool haySemilla = BosqueTropical.SemillaEncontrada;
                dialogo.text = haySemilla
                    ? "¡Volviste! La Semilla del Saber germinó. Mira la jardinera junto al camino y vuelve a leer la ficha de la planta."
                    : "El jardín necesita nuevas plantas. En el Bosque Tropical hay una Semilla del Saber. Sigue los tres senderos, reúne las llaves y abre la puerta.";
                AjustarFilas("Profesor Brickstein", "Ir al Bosque Tropical",
                    haySemilla ? "Ver la jardinera" : "Cuéntame más", "Menú del jardín");
                break;
            case Pagina.Pistas:
                dialogo.text = "El sendero rojo lleva al cauce, el verde al mosaico de la flor y el azul al camino de bloques. Cada reto te da una llave. Pulsa E cerca de los elementos para interactuar.";
                AjustarFilas("Los tres senderos", "Ir al Bosque Tropical");
                break;
            case Pagina.Principal:
                AjustarFilas("Menú principal", principal);
                break;
            case Pagina.Misiones:
                AjustarFilas("Misiones del jardín", "Primer nivel", "Misión 2", "Misión 3", "Misión 4", "Misión 5");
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
                int icono = pagina == Pagina.Conversacion || pagina == Pagina.Pistas
                    ? IconosConversacion[i]
                    : inicioIconos[(int)pagina] + i;
                iconos[i].sprite = simbolos[icono];
            }
        }
    }

    private void Pulsar(int indice)
    {
        switch (pagina)
        {
            case Pagina.Conversacion:
                if (indice == 0)
                    SeleccionarMision(1);
                else if (indice == 2)
                    Mostrar(Pagina.Principal);
                else if (BosqueTropical.SemillaEncontrada && FlorDelJardin.Señalar())
                    npcReferencia.CerrarMenu();
                else
                    Mostrar(Pagina.Pistas);
                return;
            case Pagina.Pistas:
                SeleccionarMision(1);
                return;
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
        if (pagina == Pagina.Conversacion) npcReferencia.CerrarMenu();
        else if (pagina == Pagina.Principal || pagina == Pagina.Pistas) Mostrar(Pagina.Conversacion);
        else Mostrar(Pagina.Principal);
    }

    public void SeleccionarMision(int idMision)
    {
        if (idMision == 1)
        {
            if (cargandoNivel) return;
            Scene nivel = SceneManager.GetSceneByName(PrimerNivel);
            if (nivel.isLoaded) Teletransportar(nivel);
            else
            {
                cargandoNivel = true;
                SceneManager.LoadSceneAsync(PrimerNivel, LoadSceneMode.Additive).completed += operacion =>
                {
                    cargandoNivel = false;
                    if (isActiveAndEnabled) Teletransportar(SceneManager.GetSceneByName(PrimerNivel));
                };
            }
            return;
        }
        Debug.Log("Se ha seleccionado la misión educativa número: " + idMision);
        npcReferencia.CerrarMenu();
    }

    private void Teletransportar(Scene nivel)
    {
        GameObject jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador == null || !jugador.TryGetComponent(out Rigidbody cuerpo) ||
            !jugador.TryGetComponent(out CapsuleCollider capsula))
        {
            Debug.LogError("No se encontró el cuerpo del jugador para entrar al primer nivel.", this);
            return;
        }

        foreach (GameObject raiz in nivel.GetRootGameObjects())
        {
            if (raiz.name != "Suelo") continue;
            // Centro de una celda del tramo central del terreno de 200 x 200.
            Vector3 origen = raiz.transform.TransformPoint(new Vector3(100.5f, 100f, 100.5f));
            Physics.SyncTransforms();
            if (!Physics.Raycast(origen, Vector3.down, out RaycastHit suelo, 100f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                suelo.collider.gameObject.scene != nivel) break;

            foreach (GameObject objeto in nivel.GetRootGameObjects())
                if (objeto.TryGetComponent(out BosqueTropical bosque)) bosque.RegistrarLlegada(cuerpo);

            float hastaLosPies = cuerpo.position.y - capsula.bounds.min.y;
            cuerpo.linearVelocity = Vector3.zero;
            cuerpo.angularVelocity = Vector3.zero;
            cuerpo.position = suelo.point + Vector3.up * (hastaLosPies + 0.05f);
            cuerpo.WakeUp();
            npcReferencia.CerrarMenu();
            return;
        }
        Debug.LogError("No se encontró suelo en el punto de llegada del primer nivel.", this);
    }
}
