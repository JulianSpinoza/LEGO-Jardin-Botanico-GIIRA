using UnityEngine;

public class MenuNPC : MonoBehaviour
{
    public GameObject menuCanvas; 
    public GameObject textoInteraccion; // Nuevo: Controla el texto en pantalla
    private bool isPlayerNearby = false;

    void Start()
    {
        // Asegura que el texto de interacción esté oculto al iniciar el juego
        if (textoInteraccion != null)
        {
            textoInteraccion.SetActive(false);
        }
    }

    void Update()
    {
        // Si el jugador está cerca y presiona la tecla 'E', se alterna el menú
        if (isPlayerNearby && Input.GetKeyDown(KeyCode.E))
        {
            bool isMenuActive = menuCanvas.activeSelf;
            menuCanvas.SetActive(!isMenuActive);
            
            // Si el menú se abre, ocultamos el aviso de "Presiona E", y viceversa
            if (textoInteraccion != null)
            {
                textoInteraccion.SetActive(isMenuActive); 
            }
            
            // Liberamos el ratón para poder hacer clic en los botones
            Cursor.lockState = !isMenuActive ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = !isMenuActive;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNearby = true;
            
            // Enciende el texto en pantalla cuando el jugador se acerca
            if (textoInteraccion != null)
            {
                textoInteraccion.SetActive(true);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNearby = false;
            menuCanvas.SetActive(false); // Cierra el menú
            
            // Apaga el texto en pantalla cuando el jugador se aleja
            if (textoInteraccion != null)
            {
                textoInteraccion.SetActive(false);
            }
            
            // Vuelve a ocultar y bloquear el ratón
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}