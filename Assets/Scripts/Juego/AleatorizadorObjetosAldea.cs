using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class AleatorizadorObjetosAldea : MonoBehaviour
{
    [Header("Objetos a colocar al azar")]
    [Tooltip("Arrastra aqui el objeto Linterna de la escena (si se deja vacio lo busca por nombre).")]
    public Transform linterna;
    [Tooltip("Arrastra aqui el objeto Engranaje de la escena (si se deja vacio lo busca por nombre).")]
    public Transform engranaje;

    [Header("Ajustes finos de posicion")]
    [Tooltip("Desplazamiento hacia un lado en Tocador_Cubierta para no chocar con el espejo (0.32 = como en la vista previa).")]
    public float desplazamientoLateralLinterna = 0.32f;
    [Tooltip("Distancia hacia adentro de la cama desde Cama_Piecera para que quede bien escondido debajo.")]
    public float profundidadBajoCama = 0.65f;
    [Tooltip("Altura extra en Y por si quieres despegarlos unos milimetros del suelo o mesa.")]
    public float margenAltura = 0.002f;


    private void Awake()
    {
        if (linterna == null)
        {
            GameObject goL = GameObject.Find("Linterna");
            if (goL != null) linterna = goL.transform;
        }

        if (engranaje == null)
        {
            GameObject goE = GameObject.Find("Engranaje");
            if (goE != null) engranaje = goE.transform;
        }

        colocarLinternaEnTocador();
        colocarEngranajeBajoCama();
    }

    private void colocarLinternaEnTocador()
    {
        if (linterna == null || !linterna.gameObject.activeInHierarchy) return;

        List<Renderer> cubiertas = buscarMuebles("Tocador_Cubierta");
        if (cubiertas.Count == 0)
        {
            Debug.LogWarning("[Goldy Pond] No se encontraron objetos 'Tocador_Cubierta' en la escena.");
            return;
        }

        List<Renderer> marcosEspejo = buscarMuebles("Tocador_Espejo_Marco");
        Renderer elegida = cubiertas[Random.Range(0, cubiertas.Count)];
        Bounds bCubierta = elegida.bounds;

        // 1. Eje largo (izquierda/derecha del tocador) y eje corto (fondo <-> frente)
        bool largoEnX = bCubierta.size.x >= bCubierta.size.z;
        Vector3 ejeLargo = largoEnX ? Vector3.right : Vector3.forward;
        Vector3 ejeFrente = largoEnX ? Vector3.forward : Vector3.right;

        // 2. Buscamos el Tocador_Espejo_Marco de este mismo tocador para saber hacia donde esta el frente
        Renderer marcoCercano = null;
        float mejorDist = float.MaxValue;
        foreach (Renderer m in marcosEspejo)
        {
            float d = Vector3.Distance(m.bounds.center, bCubierta.center);
            if (d < mejorDist)
            {
                mejorDist = d;
                marcoCercano = m;
            }
        }

        if (marcoCercano != null && mejorDist < 1.5f)
        {
            // El frente apunta en direccion contraria al marco del espejo
            Vector3 desdeEspejo = bCubierta.center - marcoCercano.bounds.center;
            float signoFrente = Vector3.Dot(desdeEspejo, ejeFrente) >= 0f ? 1f : -1f;
            ejeFrente *= signoFrente;
        }

        // 3. Desplazamiento lateral (costado del espejo) y hacia el borde delantero de la cubierta
        float maxLateral = Mathf.Max(0f, (Mathf.Max(bCubierta.size.x, bCubierta.size.z) * 0.5f) - 0.14f);
        float offsetLateral = Mathf.Clamp(desplazamientoLateralLinterna, -maxLateral, maxLateral);

        float fondoCubierta = Mathf.Min(bCubierta.size.x, bCubierta.size.z);
        float offsetFrente = Mathf.Max(0f, (fondoCubierta * 0.5f) - 0.14f);

        Vector3 destinoSuperficie = new Vector3(bCubierta.center.x, bCubierta.max.y + margenAltura, bCubierta.center.z)
                                    + ejeLargo * offsetLateral
                                    + ejeFrente * offsetFrente;

        apoyarBaseEnPunto(linterna, destinoSuperficie);

        Debug.Log($"[Goldy Pond] Linterna colocada al azar sobre {elegida.name}");
    }

    private void colocarEngranajeBajoCama()
    {
        if (engranaje == null || !engranaje.gameObject.activeInHierarchy) return;

        List<Renderer> pieceras = buscarMuebles("Cama_Piecera");
        if (pieceras.Count == 0)
        {
            Debug.LogWarning("[Goldy Pond] No se encontraron objetos 'Cama_Piecera' en la escena.");
            return;
        }

        Renderer elegida = pieceras[Random.Range(0, pieceras.Count)];
        Bounds bPiecera = elegida.bounds;

        // Busca el centro de la cama completa (hermano Cama_Colchon / Cama_Marco) para saber hacia que lado meterse debajo
        Vector3 centroXZ = new Vector3(bPiecera.center.x, bPiecera.min.y, bPiecera.center.z);
        if (elegida.transform.parent != null)
        {
            foreach (Renderer rHijo in elegida.transform.parent.GetComponentsInChildren<Renderer>())
            {
                if (rHijo.name.Contains("Cama_Colchon") || rHijo.name.Contains("Cama_Marco"))
                {
                    Vector3 dirHaciaCama = rHijo.bounds.center - bPiecera.center;
                    dirHaciaCama.y = 0f;
                    if (dirHaciaCama.sqrMagnitude > 0.001f)
                    {
                        centroXZ += dirHaciaCama.normalized * profundidadBajoCama;
                    }
                    break;
                }
            }
        }

        // Detecta la altura exacta del suelo debajo de la cama mediante Raycast hacia abajo
        float ySuelo = bPiecera.min.y;
        Vector3 origenRayo = new Vector3(centroXZ.x, bPiecera.center.y, centroXZ.z);
        if (Physics.Raycast(origenRayo, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            // Ignora colliders de la propia cama
            if (elegida.transform.parent == null || !hit.collider.transform.IsChildOf(elegida.transform.parent))
            {
                ySuelo = hit.point.y;
            }
        }

        Vector3 destinoSuelo = new Vector3(centroXZ.x, ySuelo + margenAltura, centroXZ.z);
        apoyarBaseEnPunto(engranaje, destinoSuelo);

        Debug.Log($"[Goldy Pond] Engranaje colocado al azar debajo de {elegida.name}");
    }

    // Busca todos los muebles cuyo nombre empiece con el prefijo (ej. Tocador_Cuerpo, Tocador_Cuerpo.001 ... .007)
    private static List<Renderer> buscarMuebles(string prefijo)
    {
        List<Renderer> lista = new List<Renderer>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (r.gameObject.name.StartsWith(prefijo))
            {
                lista.Add(r);
            }
        }
        return lista;
    }

    // Alinea la base inferior visual (bounds.min.y) y el centro horizontal (bounds.center.x/z) del objeto con el punto destino
    private static void apoyarBaseEnPunto(Transform objetivo, Vector3 puntoBase)
    {
        // Asegura que no quede emparentado a un cajon de ejecuciones anteriores
        if (objetivo.GetComponentInParent<Cajon>() != null)
        {
            objetivo.SetParent(null, true);
        }

        Renderer[] rends = objetivo.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0)
        {
            objetivo.position = puntoBase;
            return;
        }

        Bounds total = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
        {
            total.Encapsulate(rends[i].bounds);
        }

        Vector3 baseActual = new Vector3(total.center.x, total.min.y, total.center.z);
        Vector3 desplazamiento = puntoBase - baseActual;
        objetivo.position += desplazamiento;
    }
}
