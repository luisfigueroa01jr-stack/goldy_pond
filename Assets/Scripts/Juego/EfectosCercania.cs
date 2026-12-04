using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Que tan cerca esta el enemigo mas cercano: 0 = lejos, 1 = pegado a ti.
// Los villanos lo reportan cada frame (Villano en Aldea/Subterraneo, VillanoLaberinto en el laberinto).
public static class Cercania
{
    private static float valor;
    private static float metros = float.MaxValue;
    private static int cuadro = -10;

    // cerca: 0-1 segun el rango de cada villano. distancia: metros reales (en el laberinto, caminando).
    public static void reportar(float cerca, float distancia)
    {
        cerca = Mathf.Clamp01(cerca);
        if (cuadro != Time.frameCount)
        {
            cuadro = Time.frameCount;
            valor = cerca;
            metros = distancia;
        }
        else
        {
            valor = Mathf.Max(valor, cerca);
            metros = Mathf.Min(metros, distancia);
        }
    }

    // Si nadie reporto en el ultimo frame es que no hay enemigo cerca.
    public static float Actual => Time.frameCount - cuadro <= 1 ? valor : 0f;
    public static float Metros => Time.frameCount - cuadro <= 1 ? metros : float.MaxValue;
}

// Efectos visuales cuando un enemigo se acerca (ademas del temblor de camara de cada villano):
// 1) La pantalla pierde color poco a poco y se oscurece en las orillas (postprocesado de URP).
// 2) Los faroles y luces cerca de ti titilan, y si esta muy cerca se apagan por instantes.
// Se crea solo y funciona en cualquier escena con el jugador en primera persona.
[DefaultExecutionOrder(1000)] // despues de AldeaTerror, que mueve sus faroles en LateUpdate
public class EfectosCercania : MonoBehaviour
{
    [Header("Pantalla sin color")]
    [Tooltip("A esta distancia (metros) empieza a perder color y oscurecerse. Mas chico = solo cuando ya esta muy cerca.")]
    public float distanciaOscurecer = 7f;
    [Tooltip("A esta distancia o menos el efecto esta al maximo.")]
    public float distanciaMaxima = 1.5f;
    [Tooltip("Saturacion cuando el enemigo esta pegado a ti (-100 = blanco y negro).")]
    [Range(-100f, 0f)] public float saturacionMinima = -85f;
    [Tooltip("Que tanto se oscurece todo cuando esta pegado (exposicion).")]
    public float oscurecer = -0.35f;
    [Range(0f, 1f)] public float vinetaMaxima = 0.42f;

    [Header("Faroles que titilan")]
    [Tooltip("Solo titilan las luces a esta distancia de ti (metros).")]
    public float radioLuces = 30f;
    [Tooltip("A partir de esta cercania (0-1) empiezan los apagones cortos.")]
    [Range(0f, 1f)] public float inicioApagones = 0.45f;

    [Tooltip("Que tan rapido sube y baja el efecto (mas alto = mas inmediato).")]
    public float suavidad = 2.5f;

    private static EfectosCercania instancia;

    private Volume volumen;
    private float amenaza, oscuro;
    private float proximaBusqueda;
    private readonly List<(Light luz, float semilla)> luces = new List<(Light, float)>();
    // Intensidad que tenia cada luz antes de titilar; RestaurarLuces la regresa al inicio del siguiente frame.
    internal readonly Dictionary<Light, float> antes = new Dictionary<Light, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void inicializarAutomatico()
    {
        if (instancia != null)
        {
            return;
        }

        GameObject go = new GameObject("Efectos de cercania");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<EfectosCercania>();
        go.AddComponent<RestaurarLuces>().efectos = instancia;
        instancia.crearVolumen();
        SceneManager.sceneLoaded += (_, __) => instancia.alCambiarEscena();
    }

    private void alCambiarEscena()
    {
        amenaza = 0f;
        oscuro = 0f;
        antes.Clear();
        luces.Clear();
        proximaBusqueda = 0f;
        volumen.weight = 0f;
    }

    private void crearVolumen()
    {
        volumen = gameObject.AddComponent<Volume>();
        volumen.isGlobal = true;
        volumen.priority = 100f; // encima del gris del laberinto (AldeaTerror usa 50)
        VolumeProfile perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        ColorAdjustments color = perfil.Add<ColorAdjustments>(true);
        color.saturation.Override(saturacionMinima);
        color.postExposure.Override(oscurecer);
        Vignette v = perfil.Add<Vignette>(true);
        v.color.Override(Color.black);
        v.intensity.Override(vinetaMaxima);
        v.smoothness.Override(0.6f);
        volumen.profile = perfil;
        volumen.weight = 0f;
    }

    private void LateUpdate()
    {
        JugadorPrimeraPersona jugador = JugadorPrimeraPersona.Instancia;
        float objetivo = jugador != null && jugador.enabled ? Cercania.Actual : 0f;
        float suave = 1f - Mathf.Exp(-suavidad * Time.deltaTime);
        amenaza = Mathf.Lerp(amenaza, objetivo, suave);
        if (amenaza < 0.002f)
        {
            amenaza = 0f;
        }

        // 1) Color: solo a partir de distanciaOscurecer. El peso del volumen hace la mezcla (0 = normal, 1 = gris y oscuro).
        float objetivoOscuro = jugador != null && jugador.enabled
            ? 1f - Mathf.InverseLerp(distanciaMaxima, distanciaOscurecer, Cercania.Metros)
            : 0f;
        oscuro = Mathf.Lerp(oscuro, objetivoOscuro, suave);
        if (oscuro < 0.002f)
        {
            oscuro = 0f;
        }

        volumen.weight = Mathf.SmoothStep(0f, 1f, oscuro);
        if (oscuro > 0f)
        {
            asegurarPostprocesado();
        }

        // 2) Luces.
        if (amenaza <= 0.03f || jugador == null)
        {
            return;
        }

        if (Time.unscaledTime >= proximaBusqueda)
        {
            buscarLuces(jugador.transform);
        }

        Vector3 pos = jugador.transform.position;
        float t = Time.time;
        foreach (var (luz, semilla) in luces)
        {
            if (luz == null || !luz.isActiveAndEnabled)
            {
                continue;
            }

            float d = Vector3.Distance(pos, luz.transform.position);
            if (d > radioLuces)
            {
                continue;
            }

            // Mas fuerte en las luces cercanas a ti y entre mas cerca este el enemigo.
            float fuerza = amenaza * (1f - d / radioLuces * 0.6f);
            float zumbido = Mathf.PerlinNoise(t * Mathf.Lerp(4f, 14f, amenaza), semilla);
            float factor = 1f - fuerza * 0.6f * zumbido;

            // Apagones cortos cuando ya esta cerca.
            if (amenaza > inicioApagones)
            {
                float k = Mathf.InverseLerp(inicioApagones, 1f, amenaza);
                bool corte = Mathf.PerlinNoise(t * 2.2f, semilla + 37f) > 0.78f - 0.25f * k
                          && Mathf.PerlinNoise(t * 20f, semilla + 11f) > 0.45f;
                if (corte)
                {
                    factor = 0.05f;
                }
            }

            antes[luz] = luz.intensity;
            luz.intensity *= factor;
        }
    }

    private void buscarLuces(Transform jugador)
    {
        proximaBusqueda = Time.unscaledTime + 1f;
        luces.Clear();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            // No la luna, ni la linterna o luz tenue que lleva el jugador.
            if (l.type == LightType.Directional || l.transform.IsChildOf(jugador))
            {
                continue;
            }

            if (Camera.main != null && l.transform.IsChildOf(Camera.main.transform))
            {
                continue;
            }

            // Semilla fija por posicion: cada luz titila a su ritmo y no "brinca" al volver a buscarlas.
            Vector3 p = l.transform.position;
            luces.Add((l, Mathf.Abs(p.x * 12.9898f + p.y * 4.1414f + p.z * 78.233f) % 300f));
        }
    }

    private static void asegurarPostprocesado()
    {
        Camera cam = JugadorPrimeraPersona.Instancia != null && JugadorPrimeraPersona.Instancia.camara != null
            ? JugadorPrimeraPersona.Instancia.camara
            : Camera.main;
        if (cam == null)
        {
            return;
        }

        UniversalAdditionalCameraData datos = cam.GetUniversalAdditionalCameraData();
        if (datos != null && !datos.renderPostProcessing)
        {
            datos.renderPostProcessing = true;
        }
    }
}

// Al inicio de cada frame (antes que los demas scripts) cada luz que titilo regresa a como estaba,
// asi el titileo nunca se acumula y no estorba a los scripts que mueven sus propias luces.
[DefaultExecutionOrder(-1000)]
public class RestaurarLuces : MonoBehaviour
{
    internal EfectosCercania efectos;

    private void Update()
    {
        if (efectos == null)
        {
            return;
        }

        foreach (var par in efectos.antes)
        {
            if (par.Key != null)
            {
                par.Key.intensity = par.Value;
            }
        }

        efectos.antes.Clear();
    }
}
