using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class BosqueTropical : MonoBehaviour
{
    private const string Premio = "Jardin.SemillaBosqueTropical";
    public static bool SemillaEncontrada => PlayerPrefs.GetInt(Premio) != 0;
    private const float Alcance = 2.3f;
    [SerializeField] private Transform suelo;
    private readonly List<Accion> acciones = new();
    private readonly List<Transform> letreros = new();
    private readonly List<Vector2> rutasAmbientacion = new();
    private readonly Dictionary<Color, Material> materiales = new();
    private readonly GameObject[] llaves = new GameObject[3];
    private readonly GameObject[] cerraduras = new GameObject[3];
    private readonly bool[] recogidas = new bool[3];
    private readonly TMP_Text[] señalesSenderos = new TMP_Text[3];
    private static readonly string[] NombresSenderos = { "Cauce", "Escalera", "Mosaico" };
    private const int LadoMosaico = 9;
    private const float PasoBaldosa = 1.16f;
    // 0: fondo, 1: pétalos, 2: centro, 3: tallo y hojas.
    private static readonly int[] Flor =
    {
        0, 0, 0, 1, 1, 1, 0, 0, 0,
        0, 0, 1, 1, 2, 1, 1, 0, 0,
        0, 1, 1, 2, 2, 2, 1, 1, 0,
        0, 0, 1, 1, 2, 1, 1, 0, 0,
        0, 0, 0, 1, 1, 1, 0, 0, 0,
        0, 0, 0, 0, 3, 0, 0, 0, 0,
        0, 3, 3, 0, 3, 0, 3, 3, 0,
        0, 0, 3, 3, 3, 3, 3, 0, 0,
        0, 0, 0, 0, 3, 0, 0, 0, 0
    };
    private readonly int[] mosaico = new int[LadoMosaico * LadoMosaico];
    private readonly GameObject[] baldosas = new GameObject[LadoMosaico * LadoMosaico];
    private const string Leccion = "La germinación comienza cuando la semilla absorbe agua, un proceso llamado imbibición. " +
        "Con oxígeno y una temperatura adecuada, el embrión reanuda su crecimiento. La radícula suele salir primero " +
        "y forma la raíz inicial, que ancla la plántula y le permite captar agua. Al desplegar sus primeras hojas, " +
        "la plántula puede producir azúcares mediante la fotosíntesis.";

    private readonly Color[] colores = { new Color32(239, 83, 78, 255), new Color32(73, 161, 245, 255), new Color32(113, 221, 108, 255) };
    private static readonly Color Tierra = new Color32(119, 78, 49, 255);
    private static readonly Color Piedra = new Color32(100, 119, 112, 255);
    private static readonly Color Hoja = new Color32(49, 138, 74, 255);
    private static readonly Color Oro = new Color32(255, 200, 81, 255);
    private static readonly Color Tinta = new Color32(38, 35, 27, 255);
    private static readonly Color FondoMosaico = new Color32(28, 63, 56, 255);
    private static readonly Color Rosa = new Color32(249, 132, 173, 255);
    private static readonly Color VerdeTallo = new Color32(139, 222, 104, 255);

    private sealed class Accion
    {
        public Transform zona;
        public Func<bool> visible;
        public Func<string> texto;
        public Action usar;
    }

    private Vector3 centro;
    private Rigidbody jugador;
    private CapsuleCollider capsulaJugador;
    private Vector3 regreso;
    private bool entradaRegistrada;
    private bool completado;
    private bool puertaAbierta;
    private Canvas hud;
    private TMP_Text objetivo;
    private TMP_Text indicacion;
    private GameObject fichaBotanica;
    private readonly TMP_Text[] casillas = new TMP_Text[5];
    private string aviso;
    private float mostrarAvisoHasta;
    private const int LadoCauce = 10;
    private const float PasoCauce = 1.13f;
    private static readonly Vector2Int EntradaCauce = new(9, 1);
    private static readonly Vector2Int SalidaCauce = new(0, 8);
    // Los cuatro bits de cada tramo siguen el orden norte, este, sur y oeste.
    private static readonly Vector2Int[] DireccionesCauce =
    {
        new(0, 1), new(1, 0), new(0, -1), new(-1, 0)
    };
    private static readonly Vector2Int[] GirosDelCauce =
    {
        new(9, 1), new(6, 1), new(6, 4), new(3, 4), new(3, 2),
        new(1, 2), new(1, 6), new(5, 6), new(5, 8), new(0, 8)
    };
    private readonly int[,] enlacesCauce = new int[LadoCauce, LadoCauce];
    private readonly Transform[,] tuberias = new Transform[LadoCauce, LadoCauce];
    private readonly GameObject[,] aguaEnTuberias = new GameObject[LadoCauce, LadoCauce];
    private bool cauceResuelto;
    private readonly Transform[,] pulsosCauce = new Transform[LadoCauce, LadoCauce];
    private readonly Transform[,] gotasCauce = new Transform[LadoCauce, LadoCauce];
    private readonly List<(Transform pulso, Vector3 centro, Vector3 origen, Vector3 destino, Transform gota, bool fuga)> flujoVisible = new();
    private GameObject broteCauce;
    private GameObject talloMarchito;
    private GameObject aguaSalida;
    private VidaBosqueTropical vida;
    private Transform insecto, alaIzquierda, alaDerecha;
    private float comenzóFloración = -1f;
    private float comenzóOndaMosaico = -1f;
    private MaterialPropertyBlock brilloDeBaldosa;
    private Light luzCofre;
    private GameObject luzVisibleCofre;
    private const int TotalBloques = 7;
    private const float IncrementoEscalon = .46f;
    private const float PasoEscalon = 1.42f;
    private readonly int[] filaBloques = { 3, 6, 1, 5, 0, 2, 4, -1 };
    private readonly Vector3[] basesEscalera = new Vector3[TotalBloques + 1];
    private readonly GameObject[] bloquesEscalera = new GameObject[TotalBloques];
    private GameObject marcaHueco;
    private int huecoEscalera = TotalBloques;
    private int baseElegida = -1;
    private bool escaleraResuelta;
    private GameObject marcoBloque;
    private GameObject vistaPrevia;
    private readonly Stack<(int origen, int destino)> historialEscalera = new();
    private GameObject bloqueEnMovimiento;
    private Vector3 origenMovimiento;
    private Vector3 destinoMovimiento;
    private float progresoMovimiento;
    private bool mosaicoResuelto;
    private Vector3 centroMosaico;
    private GameObject marcoBaldosa;
    private GameObject modeloEnPantalla;
    private static readonly string[] SimbolosFlor = { "·", "×", "+", "|" };
    private readonly TMP_Text[] simbolosMosaico = new TMP_Text[LadoMosaico * LadoMosaico];
    private Color[] PaletaFlor() => new[] { FondoMosaico, Rosa, Oro, VerdeTallo };
    private GameObject puerta;
    private GameObject semilla;

    public void RegistrarLlegada(Rigidbody cuerpo)
    {
        if (jugador != cuerpo || !entradaRegistrada)
        {
            regreso = cuerpo.position;
            entradaRegistrada = true;
        }
        jugador = cuerpo;
        capsulaJugador = cuerpo.GetComponent<CapsuleCollider>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestaurarPremio()
    {
        SceneManager.sceneLoaded -= ColocarPremio;
        SceneManager.sceneLoaded += ColocarPremio;
    }

    private static void ColocarPremio(Scene escena, LoadSceneMode modo)
    {
        if ((escena.name != "Menu_Interactive_Scene" && escena.name != "Menu_Base_Scene") ||
            PlayerPrefs.GetInt(Premio) == 0) return;
        Scene escenario = SceneManager.GetSceneByName("Menu_Base_Scene");
        Scene interacciones = SceneManager.GetSceneByName("Menu_Interactive_Scene");
        if (!escenario.isLoaded || !interacciones.isLoaded) return;
        GameObject[] raices = interacciones.GetRootGameObjects();
        if (Array.Exists(raices, raiz => raiz.name == "Planta del Bosque Tropical")) return;

        Physics.SyncTransforms();
        foreach (GameObject raiz in raices)
        {
            var npc = raiz.GetComponentInChildren<InteraccionNPC>();
            if (!npc || !BuscarSueloDelJardin(npc.transform, escenario, out Vector3 posicion)) continue;
            var planta = new GameObject("Planta del Bosque Tropical");
            SceneManager.MoveGameObjectToScene(planta, interacciones);
            planta.transform.position = posicion;
            PiezaDePremio(planta.transform, "Jardinera", new Vector3(0, .04f, 0),
                new Vector3(.97f, .3f, .97f), Tierra);
            PiezaDePremio(planta.transform, "Sustrato", new Vector3(0, .195f, 0),
                new Vector3(.83f, .05f, .83f), Tinta);
            var brote = new GameObject("Flor germinada");
            brote.transform.SetParent(planta.transform, false);
            brote.transform.localPosition = Vector3.up * .22f;
            ConstruirPlanta(brote.transform, true, PiezaDePremio);
            for (int i = 0; i < 5; i++)
            {
                Vector3 petalo = Quaternion.Euler(0, i * 72f, 0) * Vector3.forward * .32f;
                PiezaDePremio(brote.transform, "Pétalo", petalo + Vector3.up * .98f,
                    new Vector3(.3f, .16f, .3f), Rosa);
            }
            planta.AddComponent<FlorDelJardin>().Configurar(Leccion);
            break;
        }
    }

    private static bool BuscarSueloDelJardin(Transform guia, Scene escenario, out Vector3 posicion)
    {
        Vector3[] direcciones = { guia.right, -guia.right, guia.forward, -guia.forward };
        foreach (float distancia in new[] { 5f, 4.5f, 6f, 7.5f, 3.5f, 2.5f })
            foreach (Vector3 direccion in direcciones)
            {
                Vector3 candidato = guia.position + direccion * distancia;
                float inferior = float.PositiveInfinity;
                float superior = float.NegativeInfinity;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3 rayo = candidato + new Vector3(x * .43f, 2f, z * .43f);
                        float altura = float.NegativeInfinity;
                        foreach (var impacto in Physics.RaycastAll(rayo, Vector3.down, 6f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            if (impacto.collider.gameObject.scene == escenario && impacto.normal.y > .8f)
                                altura = Mathf.Max(altura, impacto.point.y);
                        inferior = Mathf.Min(inferior, altura);
                        superior = Mathf.Max(superior, altura);
                    }
                if (superior - inferior <= .12f && Mathf.Abs(superior - guia.position.y) < 1.6f)
                {
                    candidato.y = superior;
                    posicion = candidato;
                    return true;
                }
            }
        posicion = default;
        return false;
    }

    private static void PiezaDePremio(Transform padre, string nombre, Vector3 punto, Vector3 tamano, Color color)
    {
        var pieza = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieza.name = nombre;
        pieza.transform.SetParent(padre, false);
        pieza.transform.localPosition = punto;
        pieza.transform.localScale = tamano;
        pieza.GetComponent<Collider>().enabled = false;
        var bloque = new MaterialPropertyBlock();
        bloque.SetColor("_BaseColor", color);
        bloque.SetColor("_Color", color);
        pieza.GetComponent<Renderer>().SetPropertyBlock(bloque);
    }

    private void Start()
    {
        brilloDeBaldosa = new MaterialPropertyBlock();
        centro = suelo.TransformPoint(new Vector3(100.5f, 0f, 100.5f));
        centro.y = Piso(centro);
        ConstruirPuerta();
        CrearSeñalesSenderos();
        ConstruirCauce();
        ConstruirEscalera();
        ConstruirMosaico();
        var decorado = new GameObject("Ambientación del Bosque Tropical");
        decorado.transform.SetParent(transform, false);
        var ambiente = decorado.AddComponent<AmbientacionBosqueTropical>();
        ambiente.Construir(suelo, Punto, rutasAmbientacion);
        vida = decorado.AddComponent<VidaBosqueTropical>();
        vida.Configurar(suelo, ambiente);
        CrearHUD();
        hud.enabled = false;
    }

    private void Update()
    {
        AnimarCauce();
        AvanzarMovimiento(Time.deltaTime);

        if (!jugador)
        {
            var avatar = GameObject.FindGameObjectWithTag("Player");
            if (avatar && avatar.TryGetComponent(out Rigidbody cuerpo))
            {
                jugador = cuerpo;
                capsulaJugador = cuerpo.GetComponent<CapsuleCollider>();
            }
        }
        if (!jugador) return;
        vida.Actualizar(jugador, capsulaJugador);
        ActualizarReacciones();
        Vector3 local = suelo.InverseTransformPoint(jugador.position);
        hud.enabled = local.x > 0f && local.x < 200f && local.z > 0f && local.z < 200f;
        if (!hud.enabled) return;
        bool cercaMosaico = CercaDe(centroMosaico, PasoBaldosa * LadoMosaico / 2f + 2.4f);
        if (!cercaMosaico) modeloEnPantalla.SetActive(false);
        if (cercaMosaico && Input.GetKeyDown(KeyCode.Tab) && !fichaBotanica.activeSelf)
            modeloEnPantalla.SetActive(!modeloEnPantalla.activeSelf);
        ResaltarBaldosa();
        if (modeloEnPantalla.activeSelf) return;
        bool cercaEscalera = CercaDe(basesEscalera[3], 7.2f);
        if (cercaEscalera && !recogidas[1] && Input.GetKeyDown(KeyCode.Z))
            DeshacerMovimiento();
        if (fichaBotanica.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.E)) fichaBotanica.SetActive(false);
            return;
        }

        Accion cercana = null;
        float distancia = Alcance * Alcance;
        foreach (var accion in acciones)
        {
            if (!accion.zona.gameObject.activeInHierarchy || !accion.visible()) continue;
            float actual = (jugador.position + Vector3.up * .65f - accion.zona.position).sqrMagnitude;
            if (actual >= distancia) continue;
            cercana = accion;
            distancia = actual;
        }
        if (cercana != null && Input.GetKeyDown(KeyCode.E)) cercana.usar();
        indicacion.text = Time.time < mostrarAvisoHasta ? aviso :
            cercana != null && cercana.zona.gameObject.activeInHierarchy && cercana.visible() ? "[E] " + cercana.texto() : "";
        if (Time.time >= mostrarAvisoHasta)
        {
            if (cercaMosaico) indicacion.text += "   [Tab] Modelo";
            if (cercaEscalera && historialEscalera.Count > 0 && !recogidas[1]) indicacion.text += "   [Z] Deshacer";
        }
        indicacion.transform.parent.GetComponent<Image>().enabled = indicacion.text.Length > 0;
    }

    private bool CercaDe(Vector3 punto, float radio)
    {
        Vector3 delta = jugador.position - punto;
        return Mathf.Abs(delta.y) < 6f && new Vector2(delta.x, delta.z).sqrMagnitude <= radio * radio;
    }

    private void LateUpdate()
    {
        Camera camara = Camera.main;
        if (!camara || !hud || !hud.enabled) return;
        foreach (Transform letrero in letreros)
            letrero.rotation = camara.transform.rotation;
    }

    private Transform Letrero(string mensaje, Vector3 posicion, Color color, float ancho = 5f)
    {
        var objeto = new GameObject("Letrero · " + mensaje, typeof(RectTransform));
        objeto.transform.SetParent(transform);
        objeto.transform.position = posicion;
        var texto = objeto.AddComponent<TextMeshPro>();
        texto.rectTransform.sizeDelta = new Vector2(ancho, .54f);
        texto.fontSize = 3.3f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.fontStyle = FontStyles.Bold;
        texto.color = color;
        letreros.Add(texto.transform);
        return texto.transform;
    }

    private float Piso(Vector3 punto)
    {
        Vector3 alto = new Vector3(punto.x, centro.y + 35f, punto.z);
        foreach (var impacto in Physics.RaycastAll(alto, Vector3.down, 70f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (impacto.collider.transform.IsChildOf(suelo)) return impacto.point.y;
        throw new InvalidOperationException("Falta suelo en " + punto);
    }

    private Vector3 Punto(float x, float z)
    {
        Vector3 punto = centro + new Vector3(x, 0, z);
        punto.y = Piso(punto);
        return punto;
    }

    private void Sendero(float x, float z, int reto)
    {
        Vector2 fin = new Vector2(x, z);
        rutasAmbientacion.Add(fin);
        int segmentos = Mathf.FloorToInt(fin.magnitude / 2.5f);
        for (int i = 2; i <= segmentos; i++)
        {
            Vector2 tramo = fin.normalized * (i * 2.5f);
            Vector3 origen = Punto(tramo.x, tramo.y);
            Bloque(transform, "Baldosa del sendero", origen + Vector3.up * .10f, new Vector3(.72f, .24f, .72f), colores[reto]);
        }
    }

    private void ConstruirPuerta()
    {
        Vector3 entrada = Punto(0, 6);
        float basePuerta = entrada.y;
        for (int i = -3; i <= 3; i++) entrada.y = Mathf.Max(entrada.y, Punto(i, 6).y);
        Letrero("Puerta de las tres llaves", entrada + Vector3.up * 4.15f, Oro);
        Vector3 tablero = entrada + Vector3.up * 1.65f;
        puerta = Bloque(transform, "Puerta de las tres llaves", tablero, new Vector3(3.2f, 3.3f, .5f), Tierra, true);
        Bloque(transform, "Umbral", new Vector3(entrada.x, (entrada.y + basePuerta - .6f) / 2f, entrada.z),
            new Vector3(3.25f, entrada.y - basePuerta + .6f, 1.2f), Piedra, true);
        foreach (float lado in new[] { -2f, 2f })
            Bloque(transform, "Pilar de acceso", tablero + Vector3.right * lado, new Vector3(.7f, 3.3f, 1f), Piedra, true);
        Bloque(transform, "Dintel", tablero + Vector3.up * 1.93f, new Vector3(4.7f, .55f, .95f), Piedra, true);
        for (int i = 0; i < 3; i++)
        {
            Vector3 centroCerradura = tablero + new Vector3(i - 1f, .25f, -.31f);
            cerraduras[i] = Bloque(puerta.transform, "Cerradura " + (i + 1),
                centroCerradura, new Vector3(.48f, .56f, .13f), colores[i]);
            for (int marca = 0; marca <= i; marca++)
                Bloque(cerraduras[i].transform, "Marca de cerradura",
                    centroCerradura + new Vector3((marca - i / 2f) * .105f, 0, -.073f),
                    new Vector3(.064f, .23f, .035f), Tinta);
        }
        Interactuar(Marca(entrada + new Vector3(0, .65f, -1.2f)),
            () => "Probar las tres cerraduras", AbrirPuerta, () => !puertaAbierta);

        Vector3 altar = Punto(0, 9.1f);
        Bloque(transform, "Pedestal de la semilla", altar + Vector3.up * .28f, new Vector3(1.35f, .56f, 1.35f), Piedra, true);
        semilla = Bloque(transform, "Semilla del Saber", altar + Vector3.up * 1.08f, new Vector3(.45f, .65f, .45f), Oro);
        semilla.transform.rotation = Quaternion.Euler(18, 30, 22);
        semilla.SetActive(false);
        Interactuar(semilla.transform, () => "Recoger Semilla del Saber", RecogerSemilla, () => puertaAbierta && !completado);
        Interactuar(Marca(altar + Vector3.up * .7f), () => "Leer ficha botánica",
            () => fichaBotanica.SetActive(true), () => completado);
        Interactuar(Marca(entrada + new Vector3(1.5f, .7f, -2.2f)), () => "Regresar al jardín",
            VolverAlJardin, () => completado && entradaRegistrada);
    }

    private void CrearSeñalesSenderos()
    {
        Vector2[] direcciones = { new(-3.2f, 1f), new(3.2f, 0f), new(0f, -3.8f) };
        string[] iconos = { "≈", "≡", "+" };
        for (int i = 0; i < direcciones.Length; i++)
        {
            Vector3 punto = Punto(direcciones[i].x, direcciones[i].y);
            Bloque(transform, "Poste del sendero", punto + Vector3.up * .49f, new Vector3(.15f, .98f, .15f), Tierra);
            Bloque(transform, "Señal del sendero", punto + Vector3.up * 1.02f, new Vector3(.48f, .28f, .32f), colores[i]);
            señalesSenderos[i] = Letrero(iconos[i] + "  " + NombresSenderos[i],
                punto + Vector3.up * 1.5f, colores[i], 2.9f).GetComponent<TMP_Text>();
        }
    }

    private void ConstruirCauce()
    {
        const float xCauce = -29f;
        const float zCauce = 8f;
        float ancho = LadoCauce * PasoCauce;
        Sendero(xCauce + ancho / 2 + 1f, zCauce, 0);
        Vector3 tablero = Punto(xCauce, zCauce);
        float pisoMinimo = tablero.y;
        for (float x = -ancho / 2; x <= ancho / 2; x += .35f)
            for (float z = -ancho / 2; z <= ancho / 2; z += .35f)
            {
                float altura = Punto(xCauce + x, zCauce + z).y;
                pisoMinimo = Mathf.Min(pisoMinimo, altura);
                tablero.y = Mathf.Max(tablero.y, altura);
            }
        tablero.y += .08f;
        float grosor = tablero.y - pisoMinimo + .12f;
        Bloque(transform, "Base del cauce", tablero - Vector3.up * grosor / 2,
            new Vector3(ancho, grosor, ancho), Piedra, true, tetones: false);
        Vector3 acceso = Punto(xCauce + ancho / 2 + .6f, zCauce);
        float alturaAcceso = Mathf.Max(.08f, (tablero.y - acceso.y) / 2f);
        Bloque(transform, "Escalón de acceso al cauce", acceso + Vector3.up * alturaAcceso / 2,
            new Vector3(1.2f, alturaAcceso, 2.4f), Piedra, true, tetones: false);
        Letrero("El cauce bloqueado", tablero + new Vector3(0, 1.85f, -ancho / 2), colores[0]);

        int[,] ruta = RutaCauce();
        var mezcla = new System.Random(196);
        for (int x = 0; x < LadoCauce; x++)
            for (int z = 0; z < LadoCauce; z++)
            {
                var celda = new Vector2Int(x, z);
                Vector3 punto = PuntoCauce(tablero, celda);
                Bloque(transform, "Baldosa del cauce", punto + Vector3.up * .015f,
                    new Vector3(PasoCauce - .035f, .03f, PasoCauce - .035f), Tierra);
                int enlaces = ruta[x, z];
                if (enlaces == 0 && mezcla.Next(3) == 0)
                {
                    var roca = Bloque(transform, "Roca fija", punto + Vector3.up * .16f, new Vector3(.66f, .31f, .62f), Piedra);
                    roca.transform.rotation = Quaternion.Euler(0, 18f * (x + z), 8f);
                    continue;
                }
                if (enlaces == 0) enlaces = mezcla.Next(2) == 0 ? 5 : 3;
                ConstruirTuberia(celda, punto, enlaces);
                if (celda == EntradaCauce || celda == SalidaCauce) continue;
                for (int i = mezcla.Next(4); i > 0; i--) GirarTuberia(celda);
                Interactuar(Marca(punto + Vector3.up * .45f), () => "Girar tramo de tubería", () =>
                {
                    GirarTuberia(celda);
                    ActualizarCauce();
                }, () => !cauceResuelto && capsulaJugador && SobreBaldosa(punto, PasoCauce));
            }

        Vector3 manantial = PuntoCauce(tablero, EntradaCauce) + Vector3.right * .85f;
        Bloque(transform, "Manantial", manantial + Vector3.up * .065f,
            new Vector3(.68f, .13f, .68f), colores[1]);
        Letrero("Manantial", manantial + Vector3.up * 1.12f, colores[1]);
        Interactuar(Marca(manantial + Vector3.up * .55f), () => "Leer la pista del cauce",
            () => Notificar("Gira los tramos con E. La línea azul muestra hasta dónde llega el agua.", 5f));

        Vector3 maceta = PuntoCauce(tablero, SalidaCauce) - Vector3.right * 1.12f;
        float fondoMaceta = Mathf.Min(maceta.y - .12f, Piso(maceta) - .08f);
        float apoyo = maceta.y - fondoMaceta;
        Bloque(transform, "Base de la flor del cauce", maceta - Vector3.up * apoyo / 2f,
            new Vector3(1.03f, apoyo, 1.03f), Piedra, true, tetones: false);
        Bloque(transform, "Maceta del cauce", maceta + Vector3.up * .15f,
            new Vector3(1.03f, .3f, 1.03f), Tierra, true);
        Letrero("Flor del cauce", maceta + Vector3.up * 1.75f, Oro);
        talloMarchito = Bloque(transform, "Tallo marchito", maceta + Vector3.up * .49f,
            new Vector3(.13f, .43f, .13f), Piedra);
        broteCauce = new GameObject("Flor recuperada");
        broteCauce.transform.SetParent(transform);
        broteCauce.transform.position = maceta + Vector3.up * .3f;
        ConstruirPlanta(broteCauce.transform, true, (p, n, v, t, c) => Bloque(p, n, p.position + v, t, c));
        broteCauce.SetActive(false);
        CrearInsecto();
        aguaSalida = Bloque(transform, "Agua hacia la flor", maceta + new Vector3(.65f, .065f, 0),
            new Vector3(.8f, .13f, .22f), colores[1]);
        aguaSalida.SetActive(false);
        CrearLlave(0, PuntoCauce(tablero, SalidaCauce) + Vector3.up * .7f);
        ActualizarCauce();
    }

    private static int[,] RutaCauce()
    {
        var ruta = new int[LadoCauce, LadoCauce];
        ruta[EntradaCauce.x, EntradaCauce.y] = 1 << 1;
        ruta[SalidaCauce.x, SalidaCauce.y] = 1 << 3;
        for (int i = 0; i < GirosDelCauce.Length - 1; i++)
        {
            Vector2Int actual = GirosDelCauce[i];
            Vector2Int destino = GirosDelCauce[i + 1];
            var diferencia = destino - actual;
            var paso = new Vector2Int(Math.Sign(diferencia.x), Math.Sign(diferencia.y));
            int direccion = Array.IndexOf(DireccionesCauce, paso);
            while (actual != destino)
            {
                ruta[actual.x, actual.y] |= 1 << direccion;
                actual += paso;
                ruta[actual.x, actual.y] |= 1 << ((direccion + 2) % 4);
            }
        }
        return ruta;
    }

    private static Vector3 PuntoCauce(Vector3 tablero, Vector2Int celda)
    {
        float mitad = (LadoCauce - 1) / 2f;
        return tablero + new Vector3((celda.x - mitad) * PasoCauce, 0, (celda.y - mitad) * PasoCauce);
    }

    private void ConstruirTuberia(Vector2Int celda, Vector3 punto, int enlaces)
    {
        var tubo = Marca(punto);
        tubo.name = $"Tubería {celda.x + 1}, {celda.y + 1}";
        var agua = Marca(punto);
        agua.name = "Agua del tramo";
        agua.SetParent(tubo, true);
        tuberias[celda.x, celda.y] = tubo;
        aguaEnTuberias[celda.x, celda.y] = agua.gameObject;
        enlacesCauce[celda.x, celda.y] = enlaces;
        Bloque(tubo, "Unión", punto + Vector3.up * .063f, new Vector3(.37f, .07f, .37f), Piedra);
        Bloque(agua, "Agua de la unión", punto + Vector3.up * .112f, new Vector3(.18f, .03f, .18f), colores[1]);
        for (int d = 0; d < DireccionesCauce.Length; d++)
        {
            if ((enlaces & (1 << d)) == 0) continue;
            Vector2Int eje = DireccionesCauce[d];
            Vector3 offset = new Vector3(eje.x, 0, eje.y) * PasoCauce / 4f;
            Vector3 size = eje.x == 0 ? new Vector3(.33f, .075f, PasoCauce / 2f) :
                new Vector3(PasoCauce / 2f, .075f, .33f);
            Bloque(tubo, "Canal", punto + offset + Vector3.up * .064f, size, Piedra);
            Vector3 aguaSize = eje.x == 0 ? new Vector3(.17f, .03f, size.z) : new Vector3(size.x, .03f, .17f);
            Bloque(agua, "Agua del canal", punto + offset + Vector3.up * .112f, aguaSize, colores[1]);
        }
        agua.gameObject.SetActive(false);
        pulsosCauce[celda.x, celda.y] = Bloque(transform, "Reflejo del agua", punto,
            new Vector3(.13f, .045f, .13f), new Color32(183, 243, 255, 255)).transform;
        gotasCauce[celda.x, celda.y] = Bloque(transform, "Gota en conexión abierta", punto,
            new Vector3(.115f, .115f, .115f), colores[1]).transform;
    }

    private void GirarTuberia(Vector2Int celda)
    {
        int enlaces = enlacesCauce[celda.x, celda.y];
        enlacesCauce[celda.x, celda.y] = ((enlaces << 1) & 15) | (enlaces >> 3);
        tuberias[celda.x, celda.y].Rotate(0, 90, 0, Space.World);
    }

    private void ActualizarCauce()
    {
        var visitadas = new bool[LadoCauce, LadoCauce];
        var pendientes = new Queue<Vector2Int>();
        var haciaOrigen = new Vector2Int[LadoCauce, LadoCauce];
        haciaOrigen[EntradaCauce.x, EntradaCauce.y] = Vector2Int.right;
        visitadas[EntradaCauce.x, EntradaCauce.y] = true;
        pendientes.Enqueue(EntradaCauce);
        while (pendientes.Count > 0)
        {
            Vector2Int celda = pendientes.Dequeue();
            for (int d = 0; d < DireccionesCauce.Length; d++)
            {
                if ((enlacesCauce[celda.x, celda.y] & (1 << d)) == 0) continue;
                Vector2Int vecino = celda + DireccionesCauce[d];
                if (vecino.x < 0 || vecino.x >= LadoCauce || vecino.y < 0 || vecino.y >= LadoCauce ||
                    visitadas[vecino.x, vecino.y] ||
                    (enlacesCauce[vecino.x, vecino.y] & (1 << ((d + 2) % 4))) == 0) continue;
                visitadas[vecino.x, vecino.y] = true;
                haciaOrigen[vecino.x, vecino.y] = -DireccionesCauce[d];
                pendientes.Enqueue(vecino);
            }
        }
        flujoVisible.Clear();
        for (int x = 0; x < LadoCauce; x++)
            for (int z = 0; z < LadoCauce; z++)
            {
                if (!aguaEnTuberias[x, z]) continue;
                bool mojado = visitadas[x, z];
                aguaEnTuberias[x, z].SetActive(mojado);
                Transform pulso = pulsosCauce[x, z];
                Transform gota = gotasCauce[x, z];
                pulso.gameObject.SetActive(mojado);
                gota.gameObject.SetActive(false);
                if (!mojado) continue;
                Vector2Int entrada = haciaOrigen[x, z];
                for (int d = 0; d < DireccionesCauce.Length; d++)
                {
                    Vector2Int salida = DireccionesCauce[d];
                    if (salida == entrada || (enlacesCauce[x, z] & (1 << d)) == 0) continue;
                    int nx = x + salida.x, nz = z + salida.y;
                    bool salidaFlor = x == SalidaCauce.x && z == SalidaCauce.y && salida == Vector2Int.left;
                    bool fuga = !salidaFlor && (nx < 0 || nx >= LadoCauce || nz < 0 || nz >= LadoCauce ||
                        (enlacesCauce[nx, nz] & (1 << ((d + 2) % 4))) == 0);
                    gota.gameObject.SetActive(fuga);
                    Vector3 punto = tuberias[x, z].position + Vector3.up * .135f;
                    Vector3 inicio = new Vector3(entrada.x, 0, entrada.y) * PasoCauce / 2f;
                    Vector3 fin = new Vector3(salida.x, 0, salida.y) * PasoCauce / 2f;
                    flujoVisible.Add((pulso, punto, inicio, fin, gota, fuga));
                    break;
                }
            }

        if (cauceResuelto || !visitadas[SalidaCauce.x, SalidaCauce.y]) return;
        cauceResuelto = true;
        aguaSalida.SetActive(true);
        talloMarchito.SetActive(false);
        broteCauce.SetActive(true);
        if (Application.isPlaying)
        {
            comenzóFloración = Time.time;
            broteCauce.transform.localScale = Vector3.one * .04f;
            vida?.Confirmar();
        }
        llaves[0].SetActive(true);
        Notificar("El agua llegó a la flor. Recoge la llave roja.", 4f);
    }

    private void AnimarCauce()
    {
        for (int i = 0; i < flujoVisible.Count; i++)
        {
            var tramo = flujoVisible[i];
            float fase = Mathf.Repeat(Time.time * 1.25f - i * .12f, 1f);
            tramo.pulso.position = tramo.centro + (fase < .5f ?
                Vector3.Lerp(tramo.origen, Vector3.zero, fase * 2f) :
                Vector3.Lerp(Vector3.zero, tramo.destino, fase * 2f - 1f));
            if (tramo.fuga)
            {
                float salto = Mathf.Repeat(Time.time * 2.3f, 1f);
                tramo.gota.position = tramo.centro + tramo.destino * (1f + salto * .36f) +
                    Vector3.up * (.36f * Mathf.Sin(salto * Mathf.PI));
            }
        }
    }

    private void ConstruirEscalera()
    {
        const float xCamino = 30f;
        const float zCamino = 9f;
        const float altoCofre = 3.92f;
        Sendero(xCamino, zCamino - 9f, 1);
        Vector3 sitio = Punto(xCamino, zCamino);
        float pisoMinimo = sitio.y;
        for (int x = -4; x <= 4; x++)
            for (int z = -6; z <= 8; z++)
            {
                float altura = Punto(xCamino + x, zCamino + z).y;
                sitio.y = Mathf.Max(sitio.y, altura);
                pisoMinimo = Mathf.Min(pisoMinimo, altura);
            }
        float grosor = sitio.y - pisoMinimo + .25f;
        Letrero("El camino elevado", sitio + new Vector3(0, 2.35f, -5.65f), colores[1]);
        Bloque(transform, "Base del camino elevado", sitio + new Vector3(0, -grosor / 2f, 1f),
            new Vector3(8.2f, grosor, 14.5f), Piedra, true, tetones: false);
        Vector3 acceso = Punto(xCamino, zCamino - 6.85f);
        float alturaAcceso = Mathf.Max(.08f, (sitio.y - acceso.y) / 2f);
        Bloque(transform, "Acceso al camino elevado", acceso + Vector3.up * alturaAcceso / 2f,
            new Vector3(2.4f, alturaAcceso, 1.28f), Piedra, true, tetones: false);
        Bloque(transform, "Plataforma del cofre", sitio + new Vector3(0, altoCofre / 2, 6.48f),
            new Vector3(5.8f, altoCofre, 3.06f), Tierra, true);

        for (int i = 0; i < TotalBloques; i++)
            basesEscalera[i] = sitio + Vector3.forward * ((i - 3) * PasoEscalon);
        basesEscalera[TotalBloques] = sitio + Vector3.left * 2.2f;
        marcoBloque = CrearMarco("Contorno del bloque seleccionado", Oro);
        vistaPrevia = CrearMarco("Silueta en el hueco", new Color32(173, 235, 255, 255));
        marcaHueco = Bloque(transform, "Hueco libre", basesEscalera[huecoEscalera] + Vector3.up * .045f,
            new Vector3(1.42f, .075f, 1.3f), Oro);

        for (int i = 0; i < basesEscalera.Length; i++)
        {
            int casilla = i;
            Vector3 punto = basesEscalera[i];
            Bloque(transform, "Casilla del camino elevado", punto + Vector3.up * .012f,
                new Vector3(1.5f, .025f, 1.36f), FondoMosaico);
            int pieza = filaBloques[i];
            if (pieza >= 0)
            {
                float altura = AlturaBloque(pieza);
                Color color = Color.Lerp(new Color32(39, 102, 179, 255), colores[1], pieza / (TotalBloques - 1f));
                var bloque = Bloque(transform, "Bloque " + (pieza + 1), punto + Vector3.up * altura / 2,
                    new Vector3(1.35f, altura, 1.24f), color, true);
                bloquesEscalera[pieza] = bloque;
                Letrero((pieza + 1).ToString(), punto + Vector3.up * (altura + .22f), Oro, .5f)
                    .SetParent(bloque.transform, true);
            }

            Interactuar(Marca(punto + Vector3.up * .55f),
                () => casilla == huecoEscalera ? "Mover bloque al hueco libre" :
                    baseElegida == casilla ? "Cancelar selección" : "Seleccionar bloque " + (filaBloques[casilla] + 1),
                () => UsarBaseEscalera(casilla), () => !escaleraResuelta && !bloqueEnMovimiento);
        }

        Interactuar(Marca(sitio + new Vector3(-1.45f, .6f, -5.7f)), () => "Leer la pista de la escalera",
            () => Notificar("Ordena del 1 al 7 hacia el cofre. Selecciona un bloque con E y llévalo al hueco dorado.", 6f));
        Vector3 cofre = sitio + new Vector3(1.25f, altoCofre + .24f, 6.45f);
        Bloque(transform, "Cofre azul", cofre, new Vector3(1.4f, .48f, .95f), colores[1], true);
        luzVisibleCofre = Bloque(transform, "Brillo del cofre", cofre + Vector3.up * .245f,
            new Vector3(1.08f, .065f, .67f), Oro);
        var farol = new GameObject("Luz del cofre", typeof(Light));
        farol.transform.SetParent(luzVisibleCofre.transform, false);
        farol.transform.localPosition = Vector3.up * .42f;
        luzCofre = farol.GetComponent<Light>();
        luzCofre.type = LightType.Point;
        luzCofre.color = new Color(1f, .77f, .35f);
        luzCofre.range = 3.8f;
        luzCofre.intensity = 2.1f;
        luzCofre.shadows = LightShadows.None;
        luzVisibleCofre.SetActive(false);
        CrearLlave(1, cofre + Vector3.up * .66f, () =>
            escaleraResuelta && jugador && jugador.position.y > sitio.y + altoCofre - .3f);
        llaves[1].SetActive(false);
    }

    private static float AlturaBloque(int pieza) => (pieza + 1) * IncrementoEscalon;

    private void UsarBaseEscalera(int casilla)
    {
        if (casilla != huecoEscalera)
        {
            baseElegida = baseElegida == casilla ? -1 : casilla;
            ActualizarVistaEscalera();
            Notificar(baseElegida < 0 ? "Selección cancelada." :
                "Bloque " + (filaBloques[baseElegida] + 1) + " seleccionado. Ve al hueco dorado.");
            return;
        }
        if (baseElegida < 0)
        {
            Notificar("Selecciona primero el bloque que quieres mover.");
            return;
        }

        int origen = baseElegida;
        if (!MoverBloque(origen, casilla)) return;
        historialEscalera.Push((origen, casilla));
        baseElegida = -1;
        ActualizarVistaEscalera();
    }

    private bool MoverBloque(int origen, int casilla)
    {
        if (bloqueEnMovimiento) return false;
        int pieza = filaBloques[origen];
        float altura = AlturaBloque(pieza);
        Vector3 destino = basesEscalera[casilla] + Vector3.up * altura / 2f;
        var volumen = new Bounds(destino, new Vector3(1.4f, altura, 1.29f));
        if (capsulaJugador && capsulaJugador.bounds.Intersects(volumen))
        {
            Notificar("Párate al lado del hueco para dejar entrar el bloque.");
            return false;
        }

        bloqueEnMovimiento = bloquesEscalera[pieza];
        bloqueEnMovimiento.GetComponentInChildren<BoxCollider>().enabled = false;
        origenMovimiento = bloqueEnMovimiento.transform.position;
        destinoMovimiento = destino;
        progresoMovimiento = 0f;
        filaBloques[casilla] = pieza;
        filaBloques[origen] = -1;
        huecoEscalera = origen;
        marcaHueco.transform.position = basesEscalera[huecoEscalera] + Vector3.up * .045f;
        marcaHueco.SetActive(true);
        escaleraResuelta = false;
        luzVisibleCofre.SetActive(false);
        llaves[1].SetActive(false);
        return true;
    }

    private void AvanzarMovimiento(float segundos)
    {
        if (!bloqueEnMovimiento) return;
        progresoMovimiento = Mathf.Min(1f, progresoMovimiento + segundos / .42f);
        float paso = Mathf.SmoothStep(0f, 1f, progresoMovimiento);
        var colision = bloqueEnMovimiento.GetComponentInChildren<BoxCollider>();
        float altura = colision.transform.lossyScale.y * colision.size.y;
        var volumen = new Bounds(destinoMovimiento, new Vector3(1.4f, altura, 1.29f));
        bool ocupado = capsulaJugador && capsulaJugador.bounds.Intersects(volumen);
        if (ocupado && paso > .82f)
        {
            paso = .82f;
            if (Time.time >= mostrarAvisoHasta) Notificar("Deja libre la casilla para que baje el bloque.");
        }
        bloqueEnMovimiento.transform.position = Vector3.Lerp(origenMovimiento, destinoMovimiento, paso) +
            Vector3.up * (.67f * Mathf.Sin(Mathf.PI * paso));
        if (progresoMovimiento < 1f || ocupado) return;
        bloqueEnMovimiento.transform.position = destinoMovimiento;
        colision.enabled = true;
        bloqueEnMovimiento = null;

        for (int i = 0; i < TotalBloques; i++)
            if (filaBloques[i] != i) return;
        escaleraResuelta = true;
        luzVisibleCofre.SetActive(true);
        vida?.Confirmar();
        marcaHueco.SetActive(false);
        llaves[1].SetActive(true);
        Notificar("Escalera lista. Sube por los siete bloques hasta el cofre.", 5f);
    }

    private void DeshacerMovimiento()
    {
        if (historialEscalera.Count == 0 || bloqueEnMovimiento) return;
        var anterior = historialEscalera.Peek();
        if (!MoverBloque(anterior.destino, anterior.origen)) return;
        historialEscalera.Pop();
        baseElegida = -1;
        ActualizarVistaEscalera();
        Notificar("Último movimiento deshecho.");
    }

    private void ActualizarVistaEscalera()
    {
        bool seleccionado = baseElegida >= 0;
        marcoBloque.SetActive(seleccionado);
        vistaPrevia.SetActive(seleccionado);
        if (!seleccionado) return;
        int pieza = filaBloques[baseElegida];
        float altura = AlturaBloque(pieza);
        Vector3 dimension = new Vector3(1.46f, altura + .08f, 1.35f);
        marcoBloque.transform.localScale = dimension;
        marcoBloque.transform.position = basesEscalera[baseElegida] + Vector3.up * altura / 2f;
        vistaPrevia.transform.localScale = dimension;
        vistaPrevia.transform.position = basesEscalera[huecoEscalera] + Vector3.up * altura / 2f;
    }

    private GameObject CrearMarco(string nombre, Color color)
    {
        var grupo = new GameObject(nombre);
        grupo.transform.SetParent(transform, false);
        for (int eje = 0; eje < 3; eje++)
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Vector3 punto = Vector3.zero;
                    punto[(eje + 1) % 3] = a * .5f;
                    punto[(eje + 2) % 3] = b * .5f;
                    Vector3 tamaño = Vector3.one * .035f;
                    tamaño[eje] = 1f;
                    Bloque(grupo.transform, "Arista", grupo.transform.position + punto, tamaño, color);
                }
        grupo.SetActive(false);
        return grupo;
    }

    private void ConstruirMosaico()
    {
        const float zMosaico = -29f;
        const float pasoModelo = .28f;
        float ancho = PasoBaldosa * LadoMosaico;
        Sendero(0, zMosaico + ancho / 2f + 1f, 2);
        Vector3 tablero = Punto(0, zMosaico);
        float pisoMinimo = tablero.y;
        for (float x = -ancho / 2; x <= ancho / 2; x += .35f)
            for (float z = -ancho / 2; z <= ancho / 2; z += .35f)
            {
                float altura = Punto(x, zMosaico + z).y;
                tablero.y = Mathf.Max(tablero.y, altura);
                pisoMinimo = Mathf.Min(pisoMinimo, altura);
            }
        tablero.y += .08f;
        centroMosaico = tablero;
        marcoBaldosa = CrearMarco("Baldosa bajo el jugador", new Color32(224, 250, 255, 255));
        marcoBaldosa.transform.localScale = new Vector3(PasoBaldosa - .045f, .08f, PasoBaldosa - .045f);
        float grosor = tablero.y - pisoMinimo + .12f;
        Bloque(transform, "Base del mosaico", tablero - Vector3.up * grosor / 2,
            new Vector3(ancho, grosor, ancho), Piedra, true, tetones: false);
        float zAcceso = zMosaico + ancho / 2 + .6f;
        Vector3 acceso = Punto(0, zAcceso);
        float alturaAcceso = Mathf.Max(.08f, (tablero.y - acceso.y) / 2f);
        Bloque(transform, "Escalón de acceso al mosaico", acceso + Vector3.up * alturaAcceso / 2,
            new Vector3(2.4f, alturaAcceso, 1.2f), Piedra, true, tetones: false);
        Letrero("El mosaico de la flor", tablero + new Vector3(0, 1.85f, -ancho / 2), colores[2]);

        Vector3 referencia = Punto(7.2f, zMosaico + 2f);
        float anchoModelo = pasoModelo * LadoMosaico + .1f;
        Bloque(transform, "Soporte del modelo", referencia + Vector3.up * .29f,
            new Vector3(anchoModelo, .58f, anchoModelo), Tierra, true, tetones: false);
        referencia.y += .6f;
        Letrero("Modelo de la flor", referencia + Vector3.up * 1.03f, Oro);
        var paleta = PaletaFlor();
        var mezcla = new System.Random(1234);
        for (int i = 0; i < mosaico.Length; i++)
        {
            int indice = i;
            Vector3 punto = CentroBaldosa(tablero, i, PasoBaldosa);
            mosaico[i] = mezcla.Next(3) == 0 ? (Flor[i] + mezcla.Next(1, paleta.Length)) % paleta.Length : Flor[i];
            baldosas[i] = Bloque(transform, "Baldosa " + (i + 1), punto + Vector3.up * .015f,
                new Vector3(PasoBaldosa - .04f, .03f, PasoBaldosa - .04f), paleta[mosaico[i]]);
            simbolosMosaico[i] = SimboloEnBaldosa(punto, PasoBaldosa, mosaico[i]);
            Vector3 modelo = CentroBaldosa(referencia, i, pasoModelo);
            Bloque(transform, "Baldosa del modelo", modelo,
                new Vector3(pasoModelo - .012f, .04f, pasoModelo - .012f), paleta[Flor[i]]);
            SimboloEnBaldosa(modelo, pasoModelo, Flor[i]);
            Interactuar(Marca(punto + Vector3.up * .45f), () => "Cambiar esta baldosa", () => CambiarBaldosa(indice, paleta),
                () => !mosaicoResuelto && capsulaJugador && SobreBaldosa(punto));
        }

        Vector3 pista = referencia + new Vector3(0, -.2f, 1.4f);
        Interactuar(Marca(pista), () => "Leer la pista de la flor",
            () => Notificar("Copia la flor del modelo. Pulsa E sobre una baldosa para cambiar su color.", 5f));
        CrearLlave(2, tablero + new Vector3(0, .68f, ancho / 2 - .65f));
    }

    private static Vector3 CentroBaldosa(Vector3 centro, int indice, float paso)
    {
        int mitad = LadoMosaico / 2;
        return centro + new Vector3((indice % LadoMosaico - mitad) * paso, 0,
            (indice / LadoMosaico - mitad) * paso);
    }

    private bool SobreBaldosa(Vector3 centroBaldosa, float paso = PasoBaldosa)
    {
        Bounds cuerpo = capsulaJugador.bounds;
        float diferenciaY = cuerpo.min.y - centroBaldosa.y;
        float mitad = paso / 2f;
        // Intervalos semiabiertos para que un borde compartido pertenezca a una sola baldosa.
        Vector3 delta = cuerpo.center - centroBaldosa;
        return diferenciaY >= -.1f && diferenciaY <= .13f &&
            delta.x >= -mitad && delta.x < mitad && delta.z >= -mitad && delta.z < mitad;
    }

    private void ResaltarBaldosa()
    {
        marcoBaldosa.SetActive(false);
        if (!capsulaJugador || mosaicoResuelto || !CercaDe(centroMosaico, 8f)) return;
        for (int i = 0; i < mosaico.Length; i++)
        {
            Vector3 punto = CentroBaldosa(centroMosaico, i, PasoBaldosa);
            if (!SobreBaldosa(punto)) continue;
            marcoBaldosa.transform.position = punto + Vector3.up * .05f;
            marcoBaldosa.SetActive(true);
            break;
        }
    }

    private TMP_Text SimboloEnBaldosa(Vector3 punto, float tamaño, int figura)
    {
        var objeto = new GameObject("Símbolo del mosaico", typeof(RectTransform));
        objeto.transform.SetParent(transform, false);
        objeto.transform.SetPositionAndRotation(punto + Vector3.up * .05f, Quaternion.Euler(90f, 0, 180f));
        var texto = objeto.AddComponent<TextMeshPro>();
        texto.rectTransform.sizeDelta = Vector2.one * tamaño;
        texto.fontSize = tamaño * 5f;
        texto.alignment = TextAlignmentOptions.Center;
        texto.fontStyle = FontStyles.Bold;
        AplicarSimbolo(texto, figura);
        return texto;
    }

    private static void AplicarSimbolo(TMP_Text texto, int figura)
    {
        texto.text = SimbolosFlor[figura];
        texto.color = figura == 0 ? Color.white : Tinta;
    }

    private void CambiarBaldosa(int indice, Color[] paleta)
    {
        mosaico[indice] = (mosaico[indice] + 1) % paleta.Length;
        Pintar(baldosas[indice], paleta[mosaico[indice]]);
        AplicarSimbolo(simbolosMosaico[indice], mosaico[indice]);

        for (int i = 0; i < mosaico.Length; i++)
            if (mosaico[i] != Flor[i]) return;
        mosaicoResuelto = true;
        comenzóOndaMosaico = Time.time;
        vida?.Confirmar();
        llaves[2].SetActive(true);
        Notificar("¡Flor completa! Recoge la llave verde junto al tablero.", 4f);
    }

    private void CrearInsecto()
    {
        Vector3 flor = broteCauce.transform.position + Vector3.up;
        insecto = Bloque(transform, "Insecto polinizador", flor, new Vector3(.105f, .095f, .27f), Tinta).transform;
        alaIzquierda = Bloque(insecto, "Ala izquierda", flor + Vector3.left * .13f,
            new Vector3(.26f, .035f, .24f), Oro).transform;
        alaDerecha = Bloque(insecto, "Ala derecha", flor + Vector3.right * .13f,
            new Vector3(.26f, .035f, .24f), Oro).transform;
        insecto.gameObject.SetActive(false);
    }

    private void ActualizarReacciones()
    {
        if (comenzóFloración >= 0f)
        {
            float edad = Time.time - comenzóFloración;
            float tamaño = Mathf.SmoothStep(.04f, 1f, Mathf.Clamp01(edad / 1.2f));
            broteCauce.transform.localScale = Vector3.one * tamaño;
            insecto.gameObject.SetActive(edad >= .75f);
            if (edad >= .75f)
            {
                float ángulo = edad * 2.2f;
                float radio = Mathf.Lerp(2f, .57f, Mathf.Clamp01((edad - .75f) / 2f));
                insecto.position = broteCauce.transform.position +
                    new Vector3(Mathf.Cos(ángulo) * radio, 1.05f + .19f * Mathf.Sin(edad * 4.4f), Mathf.Sin(ángulo) * radio);
                insecto.rotation = Quaternion.Euler(0, -ángulo * Mathf.Rad2Deg, 0);
                float batido = Mathf.Sin(edad * 57f) * 46f;
                alaIzquierda.localRotation = Quaternion.Euler(0, 0, batido);
                alaDerecha.localRotation = Quaternion.Euler(0, 0, -batido);
            }
        }

        if (comenzóOndaMosaico >= 0f)
        {
            float edad = Time.time - comenzóOndaMosaico;
            bool terminó = edad > 2.05f;
            Color[] paleta = PaletaFlor();
            for (int i = 0; i < baldosas.Length; i++)
            {
                var renderer = baldosas[i].GetComponentInChildren<Renderer>();
                if (terminó)
                {
                    renderer.SetPropertyBlock(null);
                    continue;
                }
                float avance = (edad - (i / LadoMosaico + i % LadoMosaico) * .092f) / .48f;
                float brillo = Mathf.Sin(Mathf.Clamp01(avance) * Mathf.PI) * .66f;
                Color color = Color.Lerp(paleta[Flor[i]], new Color(1f, .99f, .78f), brillo);
                brilloDeBaldosa.SetColor("_BaseColor", color);
                brilloDeBaldosa.SetColor("_Color", color);
                renderer.SetPropertyBlock(brilloDeBaldosa);
            }
            if (terminó) comenzóOndaMosaico = -1f;
        }

        if (escaleraResuelta)
            luzCofre.intensity = 1.85f + .48f * Mathf.Sin(Time.time * 3.8f);
    }

    private void CrearLlave(int indice, Vector3 posicion, Func<bool> disponible = null)
    {
        var llave = new GameObject("Llave " + (indice + 1));
        llave.transform.SetParent(transform);
        llave.transform.position = posicion;
        llaves[indice] = llave;
        Color color = colores[indice];
        Vector3 barra = posicion + Vector3.right * .15f;
        Bloque(llave.transform, "Vástago", barra, new Vector3(.55f, .13f, .17f), color);
        Bloque(llave.transform, "Diente", barra + new Vector3(.20f, -.1f, 0), new Vector3(.13f, .2f, .17f), color);
        for (int i = 0; i < 4; i++)
        {
            var pos = posicion - Vector3.right * .24f + Quaternion.Euler(0, 0, i * 90) * Vector3.up * .16f;
            var borde = Bloque(llave.transform, "Aro", pos, new Vector3(.28f, .09f, .17f), color);
            borde.transform.rotation = Quaternion.Euler(0, 0, i * 90);
        }
        llave.SetActive(indice == 1);
        Interactuar(llave.transform, () => "Guardar llave " + new[] { "roja", "azul", "verde" }[indice], () =>
        {
            recogidas[indice] = true;
            llave.SetActive(false);
            Pintar(cerraduras[indice], Oro);
            señalesSenderos[indice].text = NombresSenderos[indice] + " · resuelto";
            señalesSenderos[indice].color = Oro;
            ActualizarHUD();
            vida?.Confirmar();
            Notificar("Llave guardada.");
        }, () => disponible == null || disponible());
    }

    private void AbrirPuerta()
    {
        if (!(recogidas[0] && recogidas[1] && recogidas[2]))
        {
            Notificar("La puerta necesita las tres llaves de los senderos.");
            return;
        }
        puertaAbierta = true;
        puerta.SetActive(false);
        semilla.SetActive(true);
        ActualizarHUD();
    }

    private void RecogerSemilla()
    {
        completado = true;
        semilla.SetActive(false);
        PlayerPrefs.SetInt(Premio, 1);
        PlayerPrefs.Save();
        ColocarPremio(SceneManager.GetSceneByName("Menu_Interactive_Scene"), LoadSceneMode.Additive);
        ActualizarHUD();
        fichaBotanica.SetActive(true);
    }

    private void VolverAlJardin()
    {
        jugador.linearVelocity = Vector3.zero;
        jugador.angularVelocity = Vector3.zero;
        jugador.position = regreso;
        jugador.WakeUp();
    }

    private Transform Marca(Vector3 posicion)
    {
        var objeto = new GameObject("Punto de interacción");
        objeto.transform.SetParent(transform);
        objeto.transform.position = posicion;
        return objeto.transform;
    }

    private void Interactuar(Transform zona, Func<string> texto, Action usar, Func<bool> visible = null)
    {
        acciones.Add(new Accion { zona = zona, texto = texto, usar = usar, visible = visible ?? (() => true) });
    }

    private void Notificar(string texto, float segundos = 2f)
    {
        aviso = texto;
        mostrarAvisoHasta = Time.time + segundos;
    }

    private static void ConstruirPlanta(Transform padre, bool flor, Action<Transform, string, Vector3, Vector3, Color> agregar)
    {
        agregar(padre, "Tallo", new Vector3(0, .43f, 0), new Vector3(.13f, .86f, .13f), Hoja);
        agregar(padre, "Hoja", new Vector3(-.19f, .35f, 0), new Vector3(.38f, .15f, .21f), Hoja);
        agregar(padre, "Hoja", new Vector3(.2f, .55f, 0), new Vector3(.4f, .15f, .21f), Hoja);
        if (flor)
            agregar(padre, "Flor", new Vector3(0, .95f, 0), new Vector3(.55f, .24f, .55f), Oro);
    }

    private GameObject Bloque(Transform padre, string nombre, Vector3 punto, Vector3 tamano, Color color, bool solido = false, bool tetones = true)
    {
        // Los hijos se agrupan bajo un objeto de escala unitaria para que las caras del
        // tótem y las cerraduras acompañen la rotación sin deformarse.
        var grupo = new GameObject(nombre);
        grupo.transform.SetParent(padre, true);
        grupo.transform.position = punto;
        var pieza = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pieza.transform.SetParent(grupo.transform, false);
        pieza.transform.localScale = tamano;
        pieza.GetComponent<Collider>().enabled = solido;
        Pintar(grupo, color);
        if (solido && tetones && tamano.x >= .7f && tamano.z >= .7f)
        {
            int columnas = Mathf.Clamp(Mathf.FloorToInt(tamano.x / .55f), 1, 10);
            int filas = Mathf.Clamp(Mathf.FloorToInt(tamano.z / .55f), 1, 10);
            for (int x = 0; x < columnas; x++)
                for (int z = 0; z < filas; z++)
                {
                    var circulo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    circulo.name = "Tetón";
                    circulo.transform.SetParent(grupo.transform, false);
                    circulo.transform.localPosition = new Vector3(
                        ((x + .5f) / columnas - .5f) * tamano.x, tamano.y / 2f + .04f,
                        ((z + .5f) / filas - .5f) * tamano.z);
                    circulo.transform.localScale = new Vector3(.31f, .04f, .31f);
                    circulo.GetComponent<Collider>().enabled = false;
                    circulo.GetComponent<Renderer>().sharedMaterial = materiales[color];
                }
        }
        return grupo;
    }

    private void Pintar(GameObject grupo, Color color)
    {
        if (!materiales.TryGetValue(color, out Material material))
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { color = color };
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .18f);
            materiales.Add(color, material);
        }
        grupo.GetComponentInChildren<Renderer>().sharedMaterial = material;
    }

    private void CrearHUD()
    {
        var interfaz = new GameObject("Inventario del bosque", typeof(Canvas), typeof(CanvasScaler));
        interfaz.transform.SetParent(transform, false);
        hud = interfaz.GetComponent<Canvas>();
        hud.renderMode = RenderMode.ScreenSpaceOverlay;
        hud.sortingOrder = 4;
        var escala = interfaz.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1280, 720);
        objetivo = Etiqueta("Objetivo", new Vector2(0, 1), new Vector2(242, -41), new Vector2(452, 58), 21);
        for (int i = 0; i < casillas.Length; i++)
            casillas[i] = Etiqueta("Ranura " + (i + 1), new Vector2(0, 1), new Vector2(54 + i * 77, -96),
                new Vector2(72, 45), 16);
        indicacion = Etiqueta("Interacción", new Vector2(.5f, 0), new Vector2(0, 66), new Vector2(770, 70), 22);
        indicacion.transform.parent.GetComponent<Image>().enabled = false;
        var leccion = Etiqueta("Ficha botánica", new Vector2(.5f, .5f), Vector2.zero, new Vector2(670, 330), 23);
        leccion.text = "<color=#FFE59E><size=31>De semilla a plántula</size></color>\n\n" +
            Leccion + "\n\n<size=18>[E] Continuar</size>";
        leccion.fontStyle = FontStyles.Normal;
        leccion.rectTransform.offsetMin = new Vector2(32, 12);
        leccion.rectTransform.offsetMax = new Vector2(-32, -12);
        fichaBotanica = leccion.transform.parent.gameObject;
        fichaBotanica.SetActive(false);
        CrearModeloEnPantalla();
        ActualizarHUD();
    }

    private void CrearModeloEnPantalla()
    {
        Vector2 ancla = new Vector2(.5f, .5f);
        var titulo = Etiqueta("Modelo del mosaico", ancla, Vector2.zero, new Vector2(436, 464), 24);
        titulo.alignment = TextAlignmentOptions.Top;
        titulo.rectTransform.offsetMax = new Vector2(-8, -12);
        titulo.text = "Modelo de la flor";
        modeloEnPantalla = titulo.transform.parent.gameObject;
        Color[] paleta = PaletaFlor();
        for (int i = 0; i < Flor.Length; i++)
        {
            var posicion = new Vector2((i % LadoMosaico - 4) * 39f, -(i / LadoMosaico - 4) * 39f);
            var pieza = Etiqueta("Casilla del modelo", ancla, posicion, new Vector2(37, 37), 23, modeloEnPantalla.transform);
            pieza.transform.parent.GetComponent<Image>().color = paleta[Flor[i]];
            AplicarSimbolo(pieza, Flor[i]);
        }
        Etiqueta("Cerrar modelo", ancla, new Vector2(0, -207), new Vector2(300, 35), 18,
            modeloEnPantalla.transform).text = "[Tab] Cerrar modelo";
        modeloEnPantalla.SetActive(false);
    }

    private TMP_Text Etiqueta(string nombre, Vector2 ancla, Vector2 posicion, Vector2 tamano, int talla, Transform padre = null)
    {
        var panel = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(padre ? padre : hud.transform, false);
        rect.anchorMin = rect.anchorMax = ancla;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamano;
        var fondo = panel.GetComponent<Image>();
        fondo.color = new Color32(16, 47, 40, 235);
        fondo.raycastTarget = false;
        var objeto = new GameObject("Texto", typeof(RectTransform));
        var texto = objeto.AddComponent<TextMeshProUGUI>();
        texto.rectTransform.SetParent(rect, false);
        texto.rectTransform.anchorMin = Vector2.zero;
        texto.rectTransform.anchorMax = Vector2.one;
        texto.rectTransform.offsetMin = new Vector2(8, 3);
        texto.rectTransform.offsetMax = new Vector2(-8, -3);
        texto.alignment = TextAlignmentOptions.Center;
        texto.fontSize = talla;
        texto.fontStyle = FontStyles.Bold;
        texto.color = new Color32(255, 253, 242, 255);
        texto.raycastTarget = false;
        return texto;
    }

    private void ActualizarHUD()
    {
        objetivo.text = completado ? "Semilla del Saber recuperada · Regresa al jardín" :
            puertaAbierta ? "Cruza la puerta y recoge la Semilla del Saber" :
            "El Bosque Tropical · Encuentra las tres llaves";
        for (int i = 0; i < casillas.Length; i++)
        {
            casillas[i].text = i < 3 ? (recogidas[i] ? new[] { "Roja", "Azul", "Verde" }[i] : "—") :
                i == 3 && completado ? "Semilla" : "—";
            casillas[i].color = i < 3 ? colores[i] : Oro;
        }
    }

    private void OnDestroy()
    {
        foreach (var material in materiales.Values) Destroy(material);
    }
}

