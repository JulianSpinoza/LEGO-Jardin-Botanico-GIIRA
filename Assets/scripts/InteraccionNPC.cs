
using UnityEngine;

public class NPCInteract : MonoBehaviour
{
    [Header("Interfaz")]
    public GameObject panelMisiones;

    [Header("Configuracion del Jugador")]
    public MonoBehaviour scriptDeMovimiento;
    public MonoBehaviour scriptDeCamara;

    private bool jugadorEnZona = false;
    private bool menuAbierto = false;

    private bool movimientoEstabaActivo;
    private bool camaraEstabaActiva;

    private void Update()
    {
        if (jugadorEnZona &&
            Input.GetKeyDown(KeyCode.E) &&
            !menuAbierto)
        {
            AbrirMenu();
        }

        if (menuAbierto &&
            Input.GetKeyDown(KeyCode.Escape))
        {
            CerrarMenu();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            jugadorEnZona = true;
            Debug.Log("Presiona E para ver las misiones");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            jugadorEnZona = false;

            if (menuAbierto)
                CerrarMenu();
        }
    }

    public void AbrirMenu()
    {
        if (menuAbierto || panelMisiones == null)
            return;

        menuAbierto = true;

        // Guardar estado de los controles
        movimientoEstabaActivo =
            scriptDeMovimiento != null &&
            scriptDeMovimiento.enabled;

        camaraEstabaActiva =
            scriptDeCamara != null &&
            scriptDeCamara.enabled;

        // Primero desactivar los controles
        if (scriptDeMovimiento != null)
            scriptDeMovimiento.enabled = false;

        if (scriptDeCamara != null)
            scriptDeCamara.enabled = false;

        // Desbloquear cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Activar menu
        panelMisiones.SetActive(true);

        Debug.Log("MENU ABIERTO");
        Debug.Log("Cursor: " + Cursor.lockState);
        Debug.Log("Camara desactivada: " +
            (scriptDeCamara != null &&
             !scriptDeCamara.enabled));
    }

    public void CerrarMenu()
    {
        if (!menuAbierto)
            return;

        menuAbierto = false;

        if (panelMisiones != null)
            panelMisiones.SetActive(false);

        // Restaurar estado de los controles
        if (scriptDeMovimiento != null)
            scriptDeMovimiento.enabled = movimientoEstabaActivo;

        if (scriptDeCamara != null)
            scriptDeCamara.enabled = camaraEstabaActiva;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Debug.Log("MENU CERRADO");
    }
}
