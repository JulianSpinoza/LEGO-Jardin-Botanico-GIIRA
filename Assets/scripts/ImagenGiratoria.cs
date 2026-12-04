using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Hace que una imagen (Quad o Sprite) gire lentamente sobre su eje vertical.
/// Cuando el cursor se acerca a ella en pantalla, se gira suavemente para mirar a la cámara.
/// Al alejar el cursor, retoma el giro desde donde quedó.
/// </summary>
public class ImagenGiratoria : MonoBehaviour
{
    [Header("Giro automático")]
    [Tooltip("Velocidad del giro en grados por segundo.")]
    public float velocidadGiro = 20f;

    [Tooltip("Eje (en el mundo) sobre el que gira la imagen.")]
    public Vector3 ejeGiro = Vector3.up;

    [Header("Detección del cursor")]
    [Tooltip("Distancia en píxeles entre el cursor y el centro de la imagen para considerarlo 'cerca'.")]
    public float radioDeteccion = 150f;

    [Tooltip("Cámara de referencia. Si se deja vacía, usa Camera.main.")]
    public Camera camara;

    [Header("Mirar a la cámara")]
    [Tooltip("Qué tan rápido gira hacia la cámara (más alto = más rápido).")]
    public float suavizado = 6f;

    [Tooltip("Si está activo, solo gira en el eje Y (la imagen se mantiene vertical).")]
    public bool soloEjeY = true;

    [Tooltip("Actívalo si la imagen queda de espaldas a la cámara.")]
    public bool invertirFrente = false;

    private Quaternion rotacionBase;
    private float angulo;
    private bool estabaCerca;

    void Start()
    {
        if (camara == null) camara = Camera.main;
        rotacionBase = transform.rotation;
    }

    void Update()
    {
        bool cerca = CursorCerca();

        // Al alejar el cursor, el giro continúa desde la orientación actual
        if (estabaCerca && !cerca)
        {
            rotacionBase = transform.rotation;
            angulo = 0f;
        }
        estabaCerca = cerca;

        Quaternion objetivo;
        if (cerca)
        {
            objetivo = RotacionHaciaCamara();
        }
        else
        {
            angulo = Mathf.Repeat(angulo + velocidadGiro * Time.deltaTime, 360f);
            objetivo = Quaternion.AngleAxis(angulo, ejeGiro.normalized) * rotacionBase;
        }

        // Interpolación suave e independiente de los FPS
        float t = 1f - Mathf.Exp(-suavizado * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, objetivo, t);
    }

    private bool CursorCerca()
    {
        if (camara == null) return false;

        Vector2 posCursor;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return false;
        posCursor = Mouse.current.position.ReadValue();
#else
        posCursor = Input.mousePosition;
#endif

        Vector3 posPantalla = camara.WorldToScreenPoint(transform.position);
        if (posPantalla.z < 0f) return false; // la imagen está detrás de la cámara

        return Vector2.Distance(posCursor, posPantalla) <= radioDeteccion;
    }

    private Quaternion RotacionHaciaCamara()
    {
        // En Quads y Sprites la cara visible apunta hacia -Z,
        // por eso el "forward" debe alejarse de la cámara.
        Vector3 direccion = transform.position - camara.transform.position;
        if (invertirFrente) direccion = -direccion;

        if (soloEjeY)
        {
            direccion.y = 0f;
            if (direccion.sqrMagnitude < 0.0001f) return transform.rotation;
            return Quaternion.LookRotation(direccion, Vector3.up);
        }

        return Quaternion.LookRotation(direccion, camara.transform.up);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position, ejeGiro.normalized);
    }
}
