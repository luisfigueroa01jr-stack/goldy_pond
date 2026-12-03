using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PasosJugador : MonoBehaviour
{
    [Header("Sonidos de Pasos")]
    [Tooltip("Sonido de paso al caminar (suena cada 1 segundo).")]
    public AudioClip sonidoPasoCaminar;
    [Range(0f, 1f)] public float volumenCaminar = 0.65f;

    [Tooltip("Sonido de paso al correr con Shift (suena cada 0.5 segundos).")]
    public AudioClip sonidoPasoCorrer;
    [Range(0f, 1f)] public float volumenCorrer = 0.8f;

    [Header("Sonido en el Agua")]
    [Tooltip("Sonido de pasos al caminar o correr sobre Terreno_Laguna.001 o Cylinder.032.")]
    public AudioClip sonidoPasoAgua;
    [Range(0f, 1f)] public float volumenAgua = 0.75f;
    [Tooltip("Segundos entre cada paso al caminar en el agua.")]
    public float intervaloAguaCaminar = 1.0f;
    [Tooltip("Segundos entre cada paso al correr en el agua.")]
    public float intervaloAguaCorrer = 0.5f;

    [Header("Intervalos (segundos)")]
    public float intervaloCaminar = 1.0f;
    public float intervaloCorrer = 0.5f;

    private CharacterController controller;
    private Estamina estamina;
    private AudioSource fuenteAudio;
    private float temporizadorPaso;
    private bool estabaCorriendo;

    private Renderer rendLaguna;
    private Renderer rendFuente;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        estamina = GetComponent<Estamina>();

        fuenteAudio = gameObject.AddComponent<AudioSource>();
        fuenteAudio.playOnAwake = false;
        fuenteAudio.spatialBlend = 0f; // Sonido 2D limpio para el jugador
        GameObject goLaguna = GameObject.Find("Terreno_Laguna.001");

        if (goLaguna != null) rendLaguna = goLaguna.GetComponent<Renderer>();

        GameObject goFuente = GameObject.Find("Cylinder.032");
        if (goFuente != null) rendFuente = goFuente.GetComponent<Renderer>();
    }

    private void Update()
    {
        if (SistemaDialogos.EnDialogo || !controller.isGrounded)
        {
            temporizadorPaso = 0f;
            return;
        }

        // Detecta si el jugador esta presionando WASD o flechas (avanzar, retroceder o lados)
        Vector2 mov = leerEntradaMovimiento();
        bool intentandoMoverse = mov.sqrMagnitude > 0.04f && controller.velocity.sqrMagnitude > 0.15f;

        if (!intentandoMoverse)
        {
            // Deja el temporizador casi listo para que al volver a caminar el primer paso suene pronto
            temporizadorPaso = 0f;
            estabaCorriendo = false;
            return;
        }

        // Verifica Shift + que realmente pueda correr segun Estamina (ej. en el laberinto no corre)
        bool shiftPresionado = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        bool corriendo = shiftPresionado && (estamina == null || estamina.PuedeCorrer);

        bool enAgua = sonidoPasoAgua != null && estaEnAgua();
        float intervaloActual = enAgua
            ? (corriendo ? intervaloAguaCorrer : intervaloAguaCaminar)
            : (corriendo ? intervaloCorrer : intervaloCaminar);

        if (corriendo != estabaCorriendo)
        {
            estabaCorriendo = corriendo;
            temporizadorPaso = Mathf.Min(temporizadorPaso, intervaloActual);
        }

        temporizadorPaso += Time.deltaTime;

        if (temporizadorPaso >= intervaloActual)
        {
            temporizadorPaso -= intervaloActual;
            reproducirPaso(corriendo, enAgua);
        }
    }

    private void reproducirPaso(bool corriendo, bool enAgua)
    {
        if (fuenteAudio == null) return;

        AudioClip clip;
        float baseVol;

        if (enAgua && sonidoPasoAgua != null)
        {
            clip = sonidoPasoAgua;
            baseVol = volumenAgua;
        }
        else
        {
            clip = corriendo && sonidoPasoCorrer != null ? sonidoPasoCorrer : sonidoPasoCaminar;
            baseVol = corriendo ? volumenCorrer : volumenCaminar;
        }

        if (clip == null) return;

        float vol = baseVol * ConfiguracionSonido.VolumenJuego;
        fuenteAudio.pitch = Random.Range(0.95f, 1.05f);
        fuenteAudio.PlayOneShot(clip, vol);
    }

    private bool estaEnAgua()
    {
        Vector3 pies = transform.position;

        // 1. Fuente circular (Cylinder.032): comprueba distancia radial desde el centro y altura de los pies
        if (rendFuente != null && rendFuente.gameObject.activeInHierarchy)
        {
            Bounds b = rendFuente.bounds;
            float radio = Mathf.Max(b.extents.x, b.extents.z);
            float distHorizontal = Vector2.Distance(new Vector2(pies.x, pies.z), new Vector2(b.center.x, b.center.z));

            if (distHorizontal <= radio && pies.y >= b.min.y - 0.6f && pies.y <= b.max.y + 0.5f)
            {
                return true;
            }
        }

        // 2. Laguna (Terreno_Laguna.001): rayo desde arriba hacia abajo o dentro de sus limites
        if (rendLaguna != null && rendLaguna.gameObject.activeInHierarchy)
        {
            Bounds b = rendLaguna.bounds;
            if (pies.x >= b.min.x && pies.x <= b.max.x && pies.z >= b.min.z && pies.z <= b.max.z
                && pies.y >= b.min.y - 0.8f && pies.y <= b.max.y + 0.5f)
            {
                // Si tiene collider, confirma que realmente pisas la malla de la laguna y no una isla/puente encima
                Collider col = rendLaguna.GetComponent<Collider>();
                if (col != null)
                {
                    Ray rayo = new Ray(pies + Vector3.up * 1.2f, Vector3.down);
                    if (col.Raycast(rayo, out _, 2.2f))
                    {
                        return true;
                    }
                }
                else
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static Vector2 leerEntradaMovimiento()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;

        Vector2 v = Vector2.zero;
        if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1f;
        if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1f;
        if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
        if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
        return v;
    }
}
