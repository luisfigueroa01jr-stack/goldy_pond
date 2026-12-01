using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DialogoInicioEscena : MonoBehaviour
{
    [Header("Configuracion")]
    [Tooltip("Id unico para que solo salga la primera vez que entras a la Aldea (vacio = sale siempre).")]
    public string idDialogo = "inicio_aldea";
    [Tooltip("Pequena espera en segundos tras cargar la escena antes de abrir el cuadro.")]
    public float retrasoInicial = 0.25f;

    [Header("Sonido")]
    [Tooltip("Sonido corto que suena mientras se escriben las letras.")]
    public AudioClip sonidoDialogo;
    [Range(0f, 1f)] public float volumenSonido = 0.6f;

    [Header("Dialogos (edita aqui tus lineas)")]
    public List<SistemaDialogos.LineaDialogo> lineas = new List<SistemaDialogos.LineaDialogo>();

    private IEnumerator Start()
    {
        if (lineas.Count == 0) yield break;

        if (!string.IsNullOrEmpty(idDialogo) && EstadoJuego.yaVioDialogo(idDialogo))
        {
            yield break;
        }

        if (retrasoInicial > 0f)
        {
            yield return new WaitForSeconds(retrasoInicial);
        }

        if (!string.IsNullOrEmpty(idDialogo))
        {
            EstadoJuego.marcarDialogoVisto(idDialogo);
        }

        SistemaDialogos.iniciar(lineas, sonidoDialogo, volumenSonido);
    }
}