using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EventoAparicionPortal : MonoBehaviour
{
    [Header("Referencias del Portal")]
    [Tooltip("Objeto Portal en la escena Aldea (si se deja vacio lo busca por nombre 'Portal').")]
    public Transform portalObjetivo;
    [Tooltip("Opcional: objeto dentro de Goldy_Pond_Colores > ENTORNO_GOLDY_POND si prefieres vigilar otro objeto.")]
    public GameObject entornoVigilar;

    [Header("Camara y Terremoto")]
    [Tooltip("Duracion total del giro y terremoto en segundos.")]
    public float duracionEvento = 2.6f;
    [Tooltip("Velocidad con la que la camara gira hacia el portal (mas alto = mas rapido).")]
    public float velocidadGiro = 5.5f;
    [Tooltip("Fuerza maxima del terremoto de camara (sin bordes de color).")]
    public float intensidadTerremoto = 0.055f;
    [Tooltip("Altura extra sobre el pivote del portal para apuntar al centro del arco.")]
    public float alturaObjetivoPortal = 1.6f;

    [Header("Sonido opcional del terremoto")]
    public AudioClip sonidoTerremoto;
    [Range(0f, 1f)] public float volumenTerremoto = 0.75f;

    [Header("Dialogos al terminar el terremoto (2 lineas)")]
    public AudioClip sonidoDialogo;
    [Range(0f, 1f)] public float volumenDialogo = 0.6f;
    public List<SistemaDialogos.LineaDialogo> lineas = new List<SistemaDialogos.LineaDialogo>();

    private bool yaEjecutado;
    private bool estadoAnteriorActivo;

    private void Start()
    {
        if (EstadoJuego.yaVioDialogo("evento_portal_aldea"))
        {
            yaEjecutado = true;
            return;
        }

        if (portalObjetivo == null)
        {
            GameObject p = GameObject.Find("Portal");
            if (p != null) portalObjetivo = p.transform;
        }

        if (entornoVigilar == null && portalObjetivo != null)
        {
            entornoVigilar = portalObjetivo.gameObject;
        }

        estadoAnteriorActivo = entornoVigilar != null && entornoVigilar.activeInHierarchy;
    }

    private void Update()
    {
        if (yaEjecutado || entornoVigilar == null) return;

        bool activoAhora = entornoVigilar.activeInHierarchy;

        // Detecta el instante exacto en que el portal pasa de desactivado a activo
        if (!estadoAnteriorActivo && activoAhora)
        {
            yaEjecutado = true;
            EstadoJuego.marcarDialogoVisto("evento_portal_aldea");
            StartCoroutine(secuenciaTerremotoYDialogo());
        }

        estadoAnteriorActivo = activoAhora;
    }

    private IEnumerator secuenciaTerremotoYDialogo()
    {
        // Espera un frame por si habia un dialogo cerrandose justo al activar el portal
        yield return null;

        JugadorPrimeraPersona jugador = JugadorPrimeraPersona.Instancia;
        Camera cam = Camera.main;

        if (jugador == null || cam == null || portalObjetivo == null)
        {
            iniciarDialogosFinales();
            yield break;
        }

        // Bloquea el control manual del jugador durante el giro cinematico
        jugador.enabled = false;

        AudioSource fuenteTerremoto = null;
        float volObjetivoTerremoto = volumenTerremoto * ConfiguracionSonido.VolumenJuego;
        if (sonidoTerremoto != null)
        {
            fuenteTerremoto = gameObject.AddComponent<AudioSource>();
            fuenteTerremoto.clip = sonidoTerremoto;
            fuenteTerremoto.loop = true;
            fuenteTerremoto.volume = 0f;
            fuenteTerremoto.Play();
        }

        Vector3 puntoMirar = portalObjetivo.position + Vector3.up * alturaObjetivoPortal;
        Vector3 posCamBase = cam.transform.localPosition;

        // Calculamos la rotacion horizontal (Y) del jugador y vertical (X) de la camara por el camino mas corto
        Vector3 dirMundo = (puntoMirar - cam.transform.position).normalized;
        float yawObjetivo = Quaternion.LookRotation(new Vector3(dirMundo.x, 0f, dirMundo.z)).eulerAngles.y;

        Vector3 dirLocalCam = jugador.transform.InverseTransformDirection(dirMundo);
        float pitchObjetivo = -Mathf.Asin(Mathf.Clamp(dirLocalCam.y, -0.95f, 0.95f)) * Mathf.Rad2Deg;

        float yawActual = jugador.transform.eulerAngles.y;
        float pitchActual = normalizarAngulo(cam.transform.localEulerAngles.x);

        float t = 0f;
        while (t < duracionEvento)
        {
            t += Time.deltaTime;
            float progreso = Mathf.Clamp01(t / duracionEvento);

            if (fuenteTerremoto != null)
            {
                // Entrada rapida (primeros 0.2s) y salida rapida pero fluida (ultimos 0.35s)
                float entrada = Mathf.Clamp01(t / 0.2f);
                float salida = Mathf.Clamp01((duracionEvento - t) / 0.35f);
                float curva = entrada * entrada * (3f - 2f * entrada) * (salida * salida * (3f - 2f * salida));
                fuenteTerremoto.volume = volObjetivoTerremoto * curva;
            }

            // Giro por el camino mas corto (DeltaAngle evita dar vueltas de 360 grados)
            float factorGiro = 1f - Mathf.Exp(-velocidadGiro * Time.deltaTime);
            yawActual += Mathf.DeltaAngle(yawActual, yawObjetivo) * factorGiro;
            pitchActual += Mathf.DeltaAngle(pitchActual, pitchObjetivo) * factorGiro;

            jugador.transform.rotation = Quaternion.Euler(0f, yawActual, 0f);
            cam.transform.localRotation = Quaternion.Euler(pitchActual, 0f, 0f);

            // Terremoto que sube rapido y frena fluida pero rapidamente al final
            float envolvente = Mathf.Sin(progreso * Mathf.PI);
            float amortiguacion = Mathf.Pow(1f - progreso, 1.4f);
            float amplitud = intensidadTerremoto * Mathf.Min(1f, envolvente * 2.2f) * amortiguacion;

            Vector3 vibracion = new Vector3(
                (Mathf.PerlinNoise(Time.time * 34f, 0f) - 0.5f) * 2f * amplitud,
                (Mathf.PerlinNoise(0f, Time.time * 34f) - 0.5f) * 2f * amplitud,
                0f
            );
            cam.transform.localPosition = posCamBase + vibracion;

            yield return null;
        }

        if (fuenteTerremoto != null)
        {
            fuenteTerremoto.Stop();
            Destroy(fuenteTerremoto);
        }

        // Asegura que la camara quede perfectamente quieta en su punto base y mirando al portal
        cam.transform.localPosition = posCamBase;
        jugador.transform.rotation = Quaternion.Euler(0f, yawObjetivo, 0f);
        cam.transform.localRotation = Quaternion.Euler(pitchObjetivo, 0f, 0f);

        // Lanza los 2 dialogos; SistemaDialogos reactivara al jugador automaticamente al cerrarse
        if (lineas.Count > 0)
        {
            iniciarDialogosFinales();
        }
        else
        {
            jugador.enabled = true;
        }
    }

    private void iniciarDialogosFinales()
    {
        SistemaDialogos.iniciar(lineas, sonidoDialogo, volumenDialogo, () =>
        {
            if (JugadorPrimeraPersona.Instancia != null)
            {
                JugadorPrimeraPersona.Instancia.enabled = true;
            }
        });
    }

    private static float normalizarAngulo(float angulo)
    {
        while (angulo > 180f) angulo -= 360f;
        while (angulo < -180f) angulo += 360f;
        return angulo;
    }
}
