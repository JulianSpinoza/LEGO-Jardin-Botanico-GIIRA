using UnityEngine;

public class GestorMisiones : MonoBehaviour
{
    public NPCInteract npcReferencia; // Arrastra tu NPC aquí desde el Inspector

    // Esta función se conectará a cada uno de los 5 botones
    public void SeleccionarMision(int idMision)
    {
        Debug.Log("Se ha seleccionado la misión educativa número: " + idMision);
        
        // Aquí irá la lógica futura para iniciar los objetivos de la misión

        // Cierra el menú al elegir
        npcReferencia.CerrarMenu();
    }
}