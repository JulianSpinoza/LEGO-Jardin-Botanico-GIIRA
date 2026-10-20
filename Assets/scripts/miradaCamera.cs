using UnityEngine;

public class miradaCamera : MonoBehaviour
{
    [Header("Referencias")]
    public Camera _cam;
    public Transform lookAt;   // arrastra aquí el personaje

    [Header("Cámara")]
    [Tooltip("Multiplicador del ratón. Si se siente lenta, prueba 2 o 3.")]
    public float sensitivity = 2.0f;
    [Tooltip("Distancia detrás del personaje, en unidades de mundo.")]
    public float distance = 150f;
    [Tooltip("Altura SOBRE LOS PIES del personaje a la que apunta la cámara. Con un personaje de ~400 unidades, 250 apunta al pecho/cabeza.")]
    public float height = 20f;
    [Tooltip("Inclinación inicial en grados (positivo = mira desde arriba).")]
    public float startPitch = 1f;
    public float minPitch = -20f;
    public float maxPitch = 60f;
    public bool invertY = false;

    [Header("Zoom (rueda del ratón)")]
    public float minDistance = 100f;
    public float maxDistance = 800f;
    public float zoomSpeed = 1000f;

    [Header("Cursor")]
    [Tooltip("Oculta y bloquea el cursor al jugar. Esc lo libera; un clic en la ventana lo vuelve a bloquear.")]
    public bool lockCursor = true;

    [Header("Colisión de la cámara")]
    [Tooltip("La cámara se acerca al personaje en vez de atravesar suelos y paredes.")]
    public bool collideWithWorld = true;
    public float collisionRadius = 20f;
    [Tooltip("Distancia mínima al personaje cuando algo tapa la cámara.")]
    public float minCollisionDistance = 50f;
    [Tooltip("Qué tan rápido vuelve la cámara a su distancia normal.")]
    public float recoverSpeed = 8f;
    public LayerMask collisionMask = ~0;

    private float yaw;
    private float pitch;
    private float currentDistance;
    private bool warnedMissingRefs;

    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    void Start()
    {
        // Empieza detrás del personaje, mirando hacia donde él mira.
        if (lookAt != null)
            yaw = lookAt.eulerAngles.y;
        pitch = Mathf.Clamp(startPitch, minPitch, maxPitch);
        currentDistance = distance;

        if (lockCursor)
            SetCursorLocked(true);
    }

    void OnDisable()
    {
        if (lockCursor)
            SetCursorLocked(false);
    }

    void Update()
    {
        if (lockCursor)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                SetCursorLocked(false);
            else if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                SetCursorLocked(true);
        }

        // Solo gira la cámara si el cursor está bloqueado (así no gira al usar el editor).
        bool canLook = !lockCursor || Cursor.lockState == CursorLockMode.Locked;
        if (canLook)
        {
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch += (invertY ? 1f : -1f) * Input.GetAxis("Mouse Y") * sensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.0001f)
            distance = Mathf.Clamp(distance - scroll * zoomSpeed, minDistance, maxDistance);
    }

    void LateUpdate()
    {
        if (lookAt == null || _cam == null)
        {
            if (!warnedMissingRefs)
            {
                Debug.LogWarning("Faltan referencias en miradaCamera.cs (_cam o lookAt).", this);
                warnedMissingRefs = true;
            }
            return;
        }

        // Punto al que mira la cámara: a "height" unidades sobre los pies.
        Vector3 target = lookAt.position + Vector3.up * height;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 dir = rotation * Vector3.back; // del objetivo hacia la cámara

        float allowed = collideWithWorld ? ResolveDistance(target, dir, distance) : distance;
        if (allowed < currentDistance)
            currentDistance = allowed; // al acercarse, de golpe (para no atravesar nada)
        else
            currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-recoverSpeed * Time.deltaTime));

        _cam.transform.position = target + dir * currentDistance;
        _cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
    }

    // Distancia máxima a la que puede ponerse la cámara sin atravesar colliders (ignora al propio personaje).
    float ResolveDistance(Vector3 target, Vector3 dir, float wanted)
    {
        int n = Physics.SphereCastNonAlloc(target, collisionRadius, dir, hitBuffer, wanted, collisionMask, QueryTriggerInteraction.Ignore);
        float closest = wanted;
        for (int i = 0; i < n; i++)
        {
            Collider c = hitBuffer[i].collider;
            if (c.transform.root == lookAt.root)
                continue;
            if (hitBuffer[i].distance < closest)
                closest = hitBuffer[i].distance;
        }
        return Mathf.Clamp(closest, Mathf.Min(minCollisionDistance, wanted), wanted);
    }

    void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    public Camera GetCamera()
    {
        return _cam ? _cam : Camera.main;
    }
}