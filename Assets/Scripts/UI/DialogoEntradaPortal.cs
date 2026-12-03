using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DialogoEntradaPortal : MonoBehaviour
{
    [Header("Configuracion de Activacion")]
    [Tooltip("Identificador unico en EstadoJuego para que solo salga la primera vez que entras al laberinto.")]
    public string idDialogo = "entrada_portal_laberinto";
    [Tooltip("Pequena pausa tras aparecer dentro del laberinto antes de abrir el cuadro.")]
    public float retrasoTrasEntrar = 0.25f;

    [Header("Sonido y Dialogos")]
    [Tooltip("Sonido corto que suena mientras se escriben las letras.")]
    public AudioClip sonidoDialogo;
    [Range(0f, 1f)] public float volumenSonido = 0.6f;
    public List<SistemaDialogos.LineaDialogo> lineas = new List<SistemaDialogos.LineaDialogo>();

    private bool yaActivado;

    private void Start()
    {
        if (!string.IsNullOrEmpty(idDialogo) && EstadoJuego.yaVioDialogo(idDialogo))
        {
            yaActivado = true;
        }
    }

    private void Update()
    {
        if (yaActivado || lineas.Count == 0 || SistemaDialogos.EnDialogo)
        {
            return;
        }

        JugadorPrimeraPersona jugador = JugadorPrimeraPersona.Instancia;
        if (jugador == null)
        {
            return;
        }

        // Detecta el momento exacto en que el portal teletransporta al jugador dentro del laberinto (en la escena Aldea)
        if (LaberintoAutomatico.contiene(jugador.transform.position))
        {
            yaActivado = true;
            if (!string.IsNullOrEmpty(idDialogo))
            {
                EstadoJuego.marcarDialogoVisto(idDialogo);
            }

            StartCoroutine(mostrarDialogoEntrada());
        }
    }

    private IEnumerator mostrarDialogoEntrada()
    {
        if (retrasoTrasEntrar > 0f)
        {
            yield return new WaitForSeconds(retrasoTrasEntrar);
        }

        SistemaDialogos.iniciar(lineas, sonidoDialogo, volumenSonido);
    }
}
