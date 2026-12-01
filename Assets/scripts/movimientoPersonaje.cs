using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class movimientoPersonaje : MonoBehaviour
{
    [Header("Movimiento")]
    public float moveSpeed = 4f;
    public float rotationSpeed = 10f;

    [Header("Salto")]
    [Tooltip("Altura del salto en UNIDADES DE MUNDO. Con escala 200 el personaje mide ~400, así que 150 es un salto de ~1/3 de su altura.")]
    public float jumpHeight = 150f;
    [Tooltip("Capas que cuentan como suelo (por defecto, todas; el propio personaje se ignora).")]
    public LayerMask groundMask = ~0;
    [Tooltip("Margen bajo los pies para considerar que se está en el suelo. En unidades locales: se multiplica por la escala.")]
    public float groundTolerance = 0.05f;
    [Tooltip("Segundos de gracia para saltar justo después de salir de un borde.")]
    public float coyoteTime = 0.1f;

    private Rigidbody rb;
    private CapsuleCollider col;
    private Camera cam;
    private MyTPCharacter tpc;
    private Animator anim;

    private bool jumpRequested;
    private bool isGrounded;
    private bool hasJumpParam;
    private float lastGroundedTime = -10f;

    private static readonly Collider[] groundHits = new Collider[16];

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        cam = Camera.main;

        // En tu escena este collider estaba DESACTIVADO (casilla sin marcar en el Inspector).
        // Sin collider el personaje atraviesa el suelo y todo lo demás.
        if (!col.enabled)
        {
            col.enabled = true;
            Debug.LogWarning("El Capsule Collider del personaje estaba desactivado; lo activé. Márcalo también en el Inspector.", this);
        }

        // Sin esto el personaje se vuelca al chocar con los objetos.
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        // Evita tirones de la cámara (la física corre a 50 Hz, la cámara en LateUpdate).
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        // Evita atravesar el suelo al caer o aterrizar de un salto a gran velocidad.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Sin fricción para no quedarse "pegado" a paredes al saltar contra ellas.
        // (Si arrastras NoFriction.physicMaterial al Capsule Collider, este bloque no hace nada.)
        if (col.sharedMaterial == null)
        {
            col.sharedMaterial = new PhysicsMaterial("NoFriction")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        tpc = FindObjectOfType<MyTPCharacter>();
        anim = tpc != null ? tpc.GetFullBodyAnimator() : null;
        if (anim == null)
            Debug.LogWarning("movimientoPersonaje: no se encontró el Animator; el personaje se mueve sin animación.", this);
        else
            hasJumpParam = HasParameter("jump", AnimatorControllerParameterType.Trigger);

        // El salto se calcula con la gravedad real del proyecto. Si es muy baja para
        // el tamaño del personaje, el salto "flota" durante muchos segundos.
        float height = col.bounds.size.y;
        if (Mathf.Abs(Physics.gravity.y) < height)
        {
            Debug.LogWarning(
                $"Gravedad Y = {Physics.gravity.y}, pero el personaje mide ~{height:0} unidades: el salto va a flotar. " +
                "Súbela en Edit > Project Settings > Physics > Gravity Y (p. ej. -2000).", this);
        }
    }

    void Update()
    {
        // GetButtonDown solo es fiable en Update: en FixedUpdate se pueden perder pulsaciones.
        if (Input.GetButtonDown("Jump"))
            jumpRequested = true;
    }

    static float EjeTeclas(KeyCode negativa, KeyCode positiva)
    {
        return (Input.GetKey(positiva) ? 1f : 0f) - (Input.GetKey(negativa) ? 1f : 0f);
    }

    void FixedUpdate()
    {
        if (cam == null) cam = Camera.main;

        isGrounded = CheckGrounded();
        if (isGrounded)
            lastGroundedTime = Time.time;

        int esquema = GestorMisiones.Esquema;
        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        if (esquema != 0)
        {
            bool letras = esquema == 1;
            h = EjeTeclas(letras ? KeyCode.A : KeyCode.LeftArrow, letras ? KeyCode.D : KeyCode.RightArrow);
            v = EjeTeclas(letras ? KeyCode.S : KeyCode.DownArrow, letras ? KeyCode.W : KeyCode.UpArrow);
        }
        Vector3 input = new Vector3(h, 0, v).normalized;

        Vector3 vel = rb.linearVelocity;

        if (input.magnitude > 0.1f && cam != null)
        {
            // Movimiento relativo a cámara
            Vector3 camForward = Vector3.Scale(cam.transform.forward, new Vector3(1, 0, 1)).normalized;
            Vector3 camRight = Vector3.Scale(cam.transform.right, new Vector3(1, 0, 1)).normalized;
            Vector3 moveDir = (camForward * v + camRight * h).normalized;

            // Rotación hacia la dirección de movimiento (con el Rigidbody, no con transform)
            Quaternion targetRot = Quaternion.LookRotation(moveDir);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime));

            vel.x = moveDir.x * moveSpeed;
            vel.z = moveDir.z * moveSpeed;
            ApplyAnimation(true);
        }
        else
        {
            vel.x = 0f;
            vel.z = 0f;
            ApplyAnimation(false);
        }

        // Salto: v = sqrt(2 * g * h) para alcanzar justo "jumpHeight" con la gravedad actual.
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        if (jumpRequested && canJump)
        {
            vel.y = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);
            lastGroundedTime = -10f; // consume el tiempo de gracia: sin doble salto
            if (anim != null && hasJumpParam)
                anim.SetTrigger("jump");
        }
        jumpRequested = false;

        rb.linearVelocity = vel; // vel.y conserva la gravedad
    }

    // Esfera justo bajo los pies. Usa los bounds del collider, así que respeta la escala del personaje.
    bool CheckGrounded()
    {
        Bounds b = col.bounds;
        Vector3 s = transform.lossyScale;
        float radius = col.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) * 0.9f;
        float tolerance = groundTolerance * Mathf.Abs(s.y);
        Vector3 center = new Vector3(b.center.x, b.min.y + radius - tolerance, b.center.z);

        int n = Physics.OverlapSphereNonAlloc(center, radius, groundHits, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = groundHits[i];
            if (c != col && !c.transform.IsChildOf(transform))
                return true;
        }
        return false;
    }

    bool HasParameter(string paramName, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in anim.parameters)
            if (p.name == paramName && p.type == type)
                return true;
        return false;
    }

    void ApplyAnimation(bool walking)
    {
        if (anim != null)
            anim.SetBool("walking", walking);
    }
}