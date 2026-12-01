using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Cámara que sigue la POSICIÓN del objetivo (sin heredar su rotación), con:
///  - Zoom con la rueda del ratón, con límites mínimo/máximo.
///  - Órbita con el cursor alrededor del objetivo, manteniendo la misma
///    distancia (magnitud del vector cámara-objetivo), con límites de ángulo.
///  - El ángulo 0 de la órbita es "rotacionPersonalizada".
/// Colócalo en la cámara (que NO debe ser hija del personaje).
/// Funciona con el Input System nuevo y con el Input Manager clásico.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CamaraTraslacion : MonoBehaviour
{
    public enum ModoOrbita
    {
        Desactivado,        // la cámara siempre queda en la rotación base
        ArrastrarConBoton,  // mantener un botón y mover el ratón
        PosicionDelCursor   // la posición del cursor en pantalla inclina la cámara
    }

    public enum BotonRaton { Izquierdo = 0, Derecho = 1, Central = 2 }

    // ───────────────────────── Objetivo ─────────────────────────
    [Header("Objetivo")]
    public Transform objetivo;
    [Tooltip("Ignorar saltos/caídas del personaje en el eje Y")]
    public bool bloquearAltura = false;
    [Tooltip("0 = rígido, 0.1–0.3 = suave")]
    [Range(0f, 1f)] public float suavizadoSeguimiento = 0.15f;

    // ───────────────────────── Rotación base ─────────────────────────
    [Header("Rotación base (ángulo 0 de la órbita)")]
    [Tooltip("Isométrica: (30, 45, 0)  ·  Cenital: (90, 0, 0)")]
    public Vector3 rotacionPersonalizada = new Vector3(30f, 45f, 0f);

    // ───────────────────────── Proyección ─────────────────────────
    [Header("Proyección")]
    public bool ortografica = true;
    [Tooltip("Solo en ortográfica: distancia fija entre cámara y objetivo " +
             "(no afecta al tamaño visible, solo evita que la cámara atraviese el escenario)")]
    public float distanciaOrtografica = 30f;

    // ───────────────────────── Zoom ─────────────────────────
    [Header("Zoom (rueda del ratón)")]
    public bool zoomActivo = true;
    [Tooltip("Ortográfica = tamaño ortográfico  ·  Perspectiva = distancia al objetivo")]
    public float zoomInicial = 8f;
    public float zoomMinimo = 4f;
    public float zoomMaximo = 15f;
    [Tooltip("Cuánto cambia el zoom por cada paso de la rueda")]
    public float pasoZoom = 1f;
    [Tooltip("Qué tan rápido llega al zoom deseado (más alto = más rápido)")]
    public float velocidadZoom = 10f;
    public bool invertirZoom = false;

    // ───────────────────────── Órbita ─────────────────────────
    [Header("Órbita con el cursor")]
    public ModoOrbita modoOrbita = ModoOrbita.ArrastrarConBoton;
    public BotonRaton botonArrastre = BotonRaton.Derecho;
    [Tooltip("Grados por píxel de movimiento (modo Arrastrar)")]
    public float sensibilidad = 0.2f;
    public bool invertirY = false;

    [Tooltip("Límite HORIZONTAL respecto a la rotación base, en grados (mín, máx)")]
    public Vector2 limiteHorizontal = new Vector2(-45f, 45f);
    [Tooltip("Límite VERTICAL respecto a la rotación base, en grados (mín, máx)")]
    public Vector2 limiteVertical = new Vector2(-15f, 20f);

    [Tooltip("Suavizado del giro (más alto = más rápido)")]
    public float velocidadRotacion = 12f;
    [Tooltip("Modo Arrastrar: volver a la rotación base al soltar el botón")]
    public bool volverAlSoltar = false;
    public float velocidadRetorno = 4f;
    [Tooltip("Modo Posición: zona central de la pantalla que no mueve la cámara (0–0.9)")]
    [Range(0f, 0.9f)] public float zonaMuerta = 0.1f;

    // ───────────────────────── Estado interno ─────────────────────────
    private Camera cam;
    private Vector3 pivote, velocidadPivote;
    private float zoomObjetivo, zoomActual;
    private Vector2 anguloObjetivo; // x = horizontal (yaw), y = vertical (pitch), relativos a la base
    private Vector2 anguloActual;
    private Vector2 ultimaPosRaton;
    private float alturaInicial;

    // ═════════════════════════════════════════════════════════════════

    void Start()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = ortografica;

        zoomObjetivo = zoomActual = Mathf.Clamp(zoomInicial, zoomMinimo, zoomMaximo);
        ultimaPosRaton = PosicionRaton();

        if (objetivo != null)
        {
            alturaInicial = objetivo.position.y;
            pivote = PosicionObjetivo();
        }

        Aplicar(); // sin salto al iniciar
    }

    // LateUpdate: después de que el personaje se movió en Update
    void LateUpdate()
    {
        if (objetivo == null) return;
        float dt = Time.deltaTime;

        if (Application.isFocused)
        {
            LeerZoom();
            LeerOrbita(dt);
        }

        // Suavizado de zoom y rotación (independiente de los FPS)
        zoomActual   = Mathf.Lerp(zoomActual, zoomObjetivo, 1f - Mathf.Exp(-velocidadZoom * dt));
        anguloActual = Vector2.Lerp(anguloActual, anguloObjetivo, 1f - Mathf.Exp(-velocidadRotacion * dt));

        // Se suaviza el PIVOTE (no la cámara) para que la órbita se mantenga limpia
        Vector3 destino = PosicionObjetivo();
        pivote = suavizadoSeguimiento <= 0f
            ? destino
            : Vector3.SmoothDamp(pivote, destino, ref velocidadPivote, suavizadoSeguimiento);

        Aplicar();
    }

    // ───────────────────────── Cálculo de la cámara ─────────────────────────

    void Aplicar()
    {
        Quaternion rot = Quaternion.Euler(
            rotacionPersonalizada.x + anguloActual.y,   // vertical
            rotacionPersonalizada.y + anguloActual.x,   // horizontal
            rotacionPersonalizada.z);

        float distancia;
        if (ortografica)
        {
            cam.orthographicSize = zoomActual;
            distancia = distanciaOrtografica;
        }
        else
        {
            distancia = zoomActual;
        }

        // Misma magnitud del vector cámara-objetivo, solo cambia su dirección
        transform.SetPositionAndRotation(pivote + rot * Vector3.back * distancia, rot);
    }

    Vector3 PosicionObjetivo()
    {
        Vector3 p = objetivo.position;
        if (bloquearAltura) p.y = alturaInicial;
        return p;
    }

    // ───────────────────────── Zoom ─────────────────────────

    void LeerZoom()
    {
        if (!zoomActivo) return;

        float rueda = LeerRueda();
        if (rueda == 0f) return;
        if (invertirZoom) rueda = -rueda;

        // Rueda hacia arriba = acercar (tamaño/distancia menor)
        zoomObjetivo = Mathf.Clamp(zoomObjetivo - rueda * pasoZoom, zoomMinimo, zoomMaximo);
    }

    // ───────────────────────── Órbita ─────────────────────────

    void LeerOrbita(float dt)
    {
        Vector2 pos = PosicionRaton();
        Vector2 delta = pos - ultimaPosRaton;
        ultimaPosRaton = pos;

        switch (modoOrbita)
        {
            case ModoOrbita.Desactivado:
                anguloObjetivo = Vector2.zero;
                break;

            case ModoOrbita.ArrastrarConBoton:
                if (BotonPresionado((int)botonArrastre))
                {
                    anguloObjetivo.x += delta.x * sensibilidad;
                    anguloObjetivo.y += delta.y * sensibilidad * (invertirY ? 1f : -1f);
                }
                else if (volverAlSoltar)
                {
                    anguloObjetivo = Vector2.Lerp(anguloObjetivo, Vector2.zero,
                                                  1f - Mathf.Exp(-velocidadRetorno * dt));
                }
                break;

            case ModoOrbita.PosicionDelCursor:
                // Cursor normalizado: centro = (0,0), bordes = ±1
                float nx = Mathf.Clamp(pos.x / Screen.width  * 2f - 1f, -1f, 1f);
                float ny = Mathf.Clamp(pos.y / Screen.height * 2f - 1f, -1f, 1f);
                nx = AplicarZonaMuerta(nx);
                ny = AplicarZonaMuerta(ny) * (invertirY ? 1f : -1f);

                // El borde de la pantalla corresponde exactamente al límite configurado
                anguloObjetivo.x = MapearALimite(nx, limiteHorizontal);
                anguloObjetivo.y = MapearALimite(ny, limiteVertical);
                break;
        }

        LimitarAngulos();
    }

    void LimitarAngulos()
    {
        anguloObjetivo.x = Mathf.Clamp(anguloObjetivo.x, limiteHorizontal.x, limiteHorizontal.y);
        anguloObjetivo.y = Mathf.Clamp(anguloObjetivo.y, limiteVertical.x, limiteVertical.y);

        // Evita que la cámara pase de 90° en vertical y se voltee
        float pitchTotal = rotacionPersonalizada.x + anguloObjetivo.y;
        if (pitchTotal > 89.5f)  anguloObjetivo.y = 89.5f  - rotacionPersonalizada.x;
        if (pitchTotal < -89.5f) anguloObjetivo.y = -89.5f - rotacionPersonalizada.x;
    }

    float AplicarZonaMuerta(float v)
    {
        float a = Mathf.Abs(v);
        if (a <= zonaMuerta) return 0f;
        return Mathf.Sign(v) * (a - zonaMuerta) / (1f - zonaMuerta);
    }

    // v en [-1, 1] → [limite.x, limite.y], con 0 → 0 (la rotación base)
    static float MapearALimite(float v, Vector2 limite)
    {
        return v >= 0f ? v * limite.y : -v * limite.x;
    }

    // ───────────────────────── Entrada (ambos sistemas) ─────────────────────────

    Vector2 PosicionRaton()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : ultimaPosRaton;
#else
        return Input.mousePosition;
#endif
    }

    bool BotonPresionado(int indice)
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return false;
        switch (indice)
        {
            case 0:  return Mouse.current.leftButton.isPressed;
            case 1:  return Mouse.current.rightButton.isPressed;
            default: return Mouse.current.middleButton.isPressed;
        }
#else
        return Input.GetMouseButton(indice);
#endif
    }

    // Devuelve -1, 0 o 1 por frame (igual en Windows, Mac y touchpad)
    float LeerRueda()
    {
#if ENABLE_INPUT_SYSTEM
        float y = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
        float y = Input.mouseScrollDelta.y;
#endif
        return Mathf.Abs(y) > 0.01f ? Mathf.Sign(y) : 0f;
    }

    // ───────────────────────── Editor ─────────────────────────

    void OnValidate()
    {
        zoomMinimo = Mathf.Max(0.01f, zoomMinimo);
        zoomMaximo = Mathf.Max(zoomMinimo, zoomMaximo);
        zoomInicial = Mathf.Clamp(zoomInicial, zoomMinimo, zoomMaximo);

        if (limiteHorizontal.x > 0f) limiteHorizontal.x = 0f;
        if (limiteHorizontal.y < 0f) limiteHorizontal.y = 0f;
        if (limiteVertical.x > 0f)   limiteVertical.x = 0f;
        if (limiteVertical.y < 0f)   limiteVertical.y = 0f;

        if (Application.isPlaying && cam != null)
        {
            cam.orthographic = ortografica;
            zoomObjetivo = Mathf.Clamp(zoomObjetivo, zoomMinimo, zoomMaximo);
        }
    }

    // Dibuja en la escena el pivote y el vector cámara-objetivo
    void OnDrawGizmosSelected()
    {
        if (objetivo == null) return;
        Vector3 p = Application.isPlaying ? pivote : objetivo.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(p, 0.3f);
        Gizmos.DrawLine(p, transform.position);
    }
}
