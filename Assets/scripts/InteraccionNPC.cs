using UnityEngine;

public class NPCInteract : MonoBehaviour
{
    [Header("Interfaz")]
    public GameObject panelMisiones; // Arrastra tu MenuMisiones aquí desde el Inspector

    [Header("Configuración del Jugador")]
    public MonoBehaviour scriptDeMovimiento; // Arrastra a tu jugador aquí para referenciar su script de caminar/rotar

    private bool jugadorEnZona = false;
    private bool menuAbierto = false;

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
            Debug.Log("Presiona 'E' para ver las misiones"); // Aquí puedes activar un texto flotante en el futuro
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
        menuAbierto = true;
        panelMisiones.SetActive(true);

        // Desbloquear y mostrar el cursor del mouse para elegir misión
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Inmovilizar al jugador desactivando su script de movimiento 
        // (Las físicas y la gravedad seguirán activas en el mundo)
        if (scriptDeMovimiento != null) scriptDeMovimiento.enabled = false;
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
    }
}