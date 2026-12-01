using UnityEngine;

public class InteraccionNPC : MonoBehaviour
{
    [Header("Interfaz")]
    public GameObject panelMisiones; // Arrastra tu MenuMisiones aquí desde el Inspector

    [Header("Configuración del Jugador")]
    public MonoBehaviour scriptDeMovimiento; // Arrastra a tu jugador aquí
    public MonoBehaviour scriptDeCamara; // NUEVO: Arrastra tu cámara principal aquí

    private bool jugadorEnZona = false;
    private bool menuAbierto = false;

    void Start()
    {
        if (scriptDeCamara == null)
            scriptDeCamara = FindFirstObjectByType<miradaCamera>();
    }

    void Update()
    {
        // Si el jugador está en la zona, presiona 'E' y el menú no está abierto
        if (jugadorEnZona && Input.GetKeyDown(KeyCode.E) && !menuAbierto)
        {
            AbrirMenu();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            jugadorEnZona = true;
            Debug.Log("Presiona 'E' para ver las misiones");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            jugadorEnZona = false;
            if (menuAbierto) CerrarMenu();
        }
    }

    public void AbrirMenu()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));

        menuAbierto = true;
        panelMisiones.SetActive(true);

        // Desbloquear y mostrar el cursor del mouse para elegir misión
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Inmovilizar al jugador desactivando su script de movimiento 
        if (scriptDeMovimiento != null) scriptDeMovimiento.enabled = false;
        
        // NUEVO: Apagar la cámara para que no bloquee el clic del ratón
        if (scriptDeCamara != null) scriptDeCamara.enabled = false;
    }

    public void CerrarMenu()
    {
        menuAbierto = false;
        panelMisiones.SetActive(false);

        // Volver a ocultar y bloquear el cursor para seguir jugando en 3D
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Reactivar el movimiento del jugador
        if (scriptDeMovimiento != null) scriptDeMovimiento.enabled = true;
        
        // NUEVO: Reactivar la cámara
        if (scriptDeCamara != null) scriptDeCamara.enabled = true;
    }
}
