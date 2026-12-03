using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DialogoEntradaPortal : MonoBehaviour
{
    [Header("Configuracion de Activacion")]
    [Tooltip("Identificador unico en EstadoJuego para que solo salga la primera vez.")]
    public string idDialogo = "entrada_portal_laberinto";
    [Tooltip("Si esta activo, solo se lanza si el jugador entro por el portal (Llegada == 'Portal'). Desmarcalo si quieres probarlo dando Play directo en Laberinto.")]
    public bool exigirEntradaPorPortal = true;
    [Tooltip("Pequena pausa tras completar la carga de escena antes de abrir el cuadro.")]
    public float retrasoTrasCarga = 0.2f;

    [Header("Sonido y Dialogos")]
    [Tooltip("Sonido corto que suena mientras se escriben las letras.")]
    public AudioClip sonidoDialogo;
    [Range(0f, 1f)] public float volumenSonido = 0.6f;
    public List<SistemaDialogos.LineaDialogo> lineas = new List<SistemaDialogos.LineaDialogo>();

    // Acelera la lectura de archivos y subida de texturas/mallas a GPU al cambiar de escena
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void optimizarVelocidadCarga()
    {
        Application.backgroundLoadingPriority = ThreadPriority.High;
        QualitySettings.asyncUploadTimeSlice = 8;
        QualitySettings.asyncUploadBufferSize = 32;
    }

    private IEnumerator Start()
    {
        if (lineas.Count == 0)
        {
            yield break;
        }

        // 1. Si ya vio este dialogo en la partida actual, no se repite
        if (!string.IsNullOrEmpty(idDialogo) && EstadoJuego.yaVioDialogo(idDialogo))
        {
            yield break;
        }

        // 2. Verifica que haya entrado a traves del portal (ConfigurarPortal usa ID_LLEGADA = "Portal")
        if (exigirEntradaPorPortal && EstadoJuego.Llegada != "Portal")
        {
            yield break;
        }

        // 3. Espera a que la escena Laberinto este 100% cargada y todos los Start() iniciales hayan terminado
        Scene escenaActual = gameObject.scene;
        while (!escenaActual.isLoaded)
        {
            yield return null;
        }

        yield return null;
        yield return new WaitForEndOfFrame();

        // Asegura que el jugador ya este instanciado y colocado en su punto de llegada
        while (JugadorPrimeraPersona.Instancia == null)
        {
            yield return null;
        }

        if (retrasoTrasCarga > 0f)
        {
            yield return new WaitForSeconds(retrasoTrasCarga);
        }

        // 4. Marca como visto e inicia los dialogos
        if (!string.IsNullOrEmpty(idDialogo))
        {
            EstadoJuego.marcarDialogoVisto(idDialogo);
        }

        SistemaDialogos.iniciar(lineas, sonidoDialogo, volumenSonido);
    }
}