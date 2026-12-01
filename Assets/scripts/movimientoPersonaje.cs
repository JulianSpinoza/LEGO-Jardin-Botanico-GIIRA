using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class movimientoPersonaje : MonoBehaviour
{
    [Header("Movimiento")]
    [Tooltip("Velocidad en m/s. 1.4 = andar, 4 = trotar, 6 = correr.")]
    public float moveSpeed = 4f;
    [Min(1f), Tooltip("Multiplicador de velocidad al mantener Shift.")]
    public float sprintMultiplier = 1.5f;
    public float rotationSpeed = 10f;

    [Header("Salto")]
    [Tooltip("Altura del salto en metros (unidades de mundo). Con un personaje de ~1.8 m, 1.6 permite subir un ladrillo LEGO entero (1.2 de alto) con algo de margen.")]
    public float jumpHeight = 1.6f;
    [Tooltip("Capas que cuentan como suelo (por defecto, todas; el propio personaje se ignora).")]
    public LayerMask groundMask = ~0;
    [Tooltip("Margen bajo los pies (en metros) para considerar que se está en el suelo. Se multiplica por la escala del personaje.")]
    public float groundTolerance = 0.1f;
    [Tooltip("Inclinación máxima (grados) de una superficie para contar como suelo. Las paredes de los escalones (90°) no cuentan.")]
    [Range(0f, 89f)] public float maxGroundAngle = 60f;
    [Tooltip("Segundos de gracia para saltar justo después de salir de un borde.")]
    public float coyoteTime = 0.15f;
    [Tooltip("Si pulsas salto un poco ANTES de tocar el suelo, el salto se guarda estos segundos y se hace al aterrizar.")]
    public float jumpBufferTime = 0.15f;

    [Header("Depuración")]
    [Tooltip("Dibuja en la vista Scene la comprobación de suelo (verde = en el suelo, rojo = en el aire).")]
    public bool debugGround = false;

    private Rigidbody rb;
    private CapsuleCollider col;
    private Camera cam;
    private Animator anim;

    private bool isGrounded;
    private bool hasJumpParam;
    private float lastGroundedTime = -10f;
    private float lastJumpPressedTime = -10f;
    private float lastJumpTime = -10f;

    // Lo rellena OnCollisionStay después de cada paso de física; se lee y se limpia en FixedUpdate.
    private bool contactGrounded;
    private float minGroundNormalY;

    private static readonly RaycastHit[] castHits = new RaycastHit[32];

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

        var personaje = GetComponent<MyTPCharacter>();
        anim = personaje != null ? personaje.GetFullBodyAnimator() : null;
        if (anim == null) anim = GetComponent<Animator>();
        if (anim != null) anim.applyRootMotion = false;
        if (anim == null)
            Debug.LogWarning("movimientoPersonaje: no se encontró el Animator; el personaje se mueve sin animación.", this);
        else
            hasJumpParam = HasParameter("jump", AnimatorControllerParameterType.Trigger);

        // Todo está pensado para medidas reales: gravedad -9.81 y un personaje de ~1.8 m.
        // Si el personaje mide mucho más, seguramente queda una escala antigua (p. ej. 200)
        // y el salto y la detección de suelo se verán raros.
        float height = col.bounds.size.y;
        if (height > 5f || height < 0.3f)
        {
            Debug.LogWarning(
                $"movimientoPersonaje: el personaje mide ~{height:0.##} unidades. Se esperaba ~1.8 (escala real). " +
                "Revisa la escala del objeto y la altura/radio del Capsule Collider.", this);
        }
        if (Mathf.Abs(Physics.gravity.y) < 1f)
        {
            Debug.LogWarning(
                $"movimientoPersonaje: Gravedad Y = {Physics.gravity.y}. Con gravedad casi nula no se puede saltar bien; " +
                "usa -9.81 en Edit > Project Settings > Physics.", this);
        }
    }

    void Update()
    {
        // GetButtonDown solo es fiable en Update: en FixedUpdate se pueden perder pulsaciones.
        // Guardamos CUÁNDO se pulsó, no solo "si" se pulsó: así la pulsación sobrevive
        // unos instantes si justo en ese paso de física el personaje no tocaba el suelo.
        if (Input.GetButtonDown("Jump"))
            lastJumpPressedTime = Time.time;
    }

    static float EjeTeclas(KeyCode negativa, KeyCode positiva)
    {
        return (Input.GetKey(positiva) ? 1f : 0f) - (Input.GetKey(negativa) ? 1f : 0f);
    }

    void FixedUpdate()
    {
        if (cam == null) cam = Camera.main;
        minGroundNormalY = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad);

        // Justo después de saltar, los contactos del paso anterior todavía dicen "suelo".
        // Los ignoramos un momento para que no cuente como aterrizaje (y no haya doble salto).
        bool justJumped = Time.time - lastJumpTime < 0.1f;
        isGrounded = !justJumped && (contactGrounded || CheckGrounded());
        contactGrounded = false;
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

            bool correr = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float velocidad = correr ? moveSpeed * sprintMultiplier : moveSpeed;
            vel.x = moveDir.x * velocidad;
            vel.z = moveDir.z * velocidad;
        }
        else
        {
            vel.x = 0f;
            vel.z = 0f;
        }

        // Salto: v = sqrt(2 * g * h) para alcanzar justo "jumpHeight" con la gravedad actual.
        bool jumpBuffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
        bool canJump = Time.time - lastGroundedTime <= coyoteTime;
        if (jumpBuffered && canJump)
        {
            vel.y = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * jumpHeight);
            lastJumpTime = Time.time;
            lastGroundedTime = -10f;     // consume el tiempo de gracia: sin doble salto
            lastJumpPressedTime = -10f;  // consume la pulsación
            isGrounded = false;
            if (anim != null && hasJumpParam)
                anim.SetTrigger("jump");
        }

        float velocidadHorizontal = new Vector2(vel.x, vel.z).magnitude;
        bool caminando = isGrounded && velocidadHorizontal > 0.1f;
        ApplyAnimation(caminando, caminando ? velocidadHorizontal / Mathf.Max(moveSpeed, 0.01f) : 1f);
        rb.linearVelocity = vel; // vel.y conserva la gravedad
    }

    // --- Detección de suelo -------------------------------------------------------------
    // Dos comprobaciones; basta con que una diga "suelo":
    //  1) Contactos reales de la física (OnCollisionStay) cuya normal apunta hacia arriba.
    //     Funciona siempre que el personaje esté apoyado, también sobre el borde de un escalón.
    //  2) Un SphereCast corto hacia abajo, para los pasos en que la física no reporta contacto
    //     (por ejemplo, al bajar un escalón y quedar unos milímetros en el aire).

    void OnCollisionStay(Collision collision) => EvaluateContacts(collision);
    void OnCollisionEnter(Collision collision) => EvaluateContacts(collision);

    void EvaluateContacts(Collision collision)
    {
        if (IsOwnCollider(collision.collider)) return;
        if (((1 << collision.gameObject.layer) & groundMask) == 0) return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y >= minGroundNormalY)
            {
                contactGrounded = true;
                return;
            }
        }
    }

    bool CheckGrounded()
    {
        Bounds b = col.bounds;
        Vector3 s = transform.lossyScale;
        float capsuleRadius = col.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        float radius = capsuleRadius * 0.95f;
        float tolerance = groundTolerance * Mathf.Abs(s.y);

        // La esfera empieza DENTRO de la cápsula (algo por encima del centro de la semiesfera inferior)
        // para no solaparse nunca con el suelo al empezar; un SphereCast no ve lo que ya está solapado.
        float lift = capsuleRadius * 0.5f;
        Vector3 origin = new Vector3(b.center.x, b.min.y + capsuleRadius + lift, b.center.z);
        float distance = lift + (capsuleRadius - radius) + tolerance;

        int n = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, castHits, distance,
                                           groundMask, QueryTriggerInteraction.Ignore);
        bool hitGround = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit hit = castHits[i];
            if (IsOwnCollider(hit.collider)) continue;
            if (hit.distance <= 0f && hit.point == Vector3.zero) continue; // solapado al inicio: sin dato fiable
            if (hit.normal.y < minGroundNormalY) continue;                 // pared de un escalón, no suelo
            hitGround = true;
            break;
        }

        if (debugGround)
        {
            Color c = hitGround ? Color.green : Color.red;
            Debug.DrawLine(origin, origin + Vector3.down * (distance + radius), c, Time.fixedDeltaTime);
        }
        return hitGround;
    }

    bool IsOwnCollider(Collider c)
    {
        return c == col
            || (c.attachedRigidbody != null && c.attachedRigidbody == rb)
            || c.transform.IsChildOf(transform);
    }

    bool HasParameter(string paramName, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in anim.parameters)
            if (p.name == paramName && p.type == type)
                return true;
        return false;
    }

    void ApplyAnimation(bool walking, float ritmo)
    {
        if (anim == null) return;
        anim.SetBool("walking", walking);
        anim.SetFloat("ritmoPasos", ritmo, 0.12f, Time.fixedDeltaTime);
    }

    void OnDisable()
    {
        if (anim == null) return;
        anim.SetBool("walking", false);
        anim.SetFloat("ritmoPasos", 1f);
    }

    void OnDrawGizmosSelected()
    {
        if (!debugGround || !Application.isPlaying) return;
        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(new Vector3(col.bounds.center.x, col.bounds.min.y, col.bounds.center.z),
                              col.radius * Mathf.Abs(transform.lossyScale.x) * 0.3f);
    }
}
