using UnityEngine;

// Cajon que se abre y se cierra con E deslizandose hacia afuera del mueble.
// El origen del cajon esta en su frente (asi viene de Blender) y la caja del cajon queda atras,
// por eso "afuera" es del centro de la malla hacia el origen.
// Lo que pongas adentro (pines, llave, nota...) se mueve con el cajon:
// - Cerrado: no se puede agarrar (solo sale "(E) Abrir cajon").
// - Abierto con algo adentro: sale "(E) Recoger ..." en vez de cerrar.
// - Ya vacio: se puede cerrar.
public class Cajon : Interactuable
{
    [Tooltip("Como aparece en el aviso: (E) Abrir <nombre>.")]
    public string nombre = "cajón";
    [Tooltip("Cuanto sale al abrirse, en metros.")]
    public float distancia = 0.22f;
    [Tooltip("Segundos que tarda en abrirse o cerrarse.")]
    [Min(0.05f)] public float duracion = 0.35f;

    public bool Abierto { get; private set; }

    private readonly System.Collections.Generic.List<ObjetoRecogible> adentro = new System.Collections.Generic.List<ObjetoRecogible>();
    private Vector3 cerrado, afuera;
    private float progreso = 1f, desde, hasta, actual;

    [Header("Borde de seleccion")]
    [Tooltip("Grosor del borde blanco solido en metros.")]
    public float grosorBorde = 0.006f;

    private GameObject objBorde;
    private static Cajon cajonMirado;
    private static int ultimoFrameRaycast = -1;
    private static Material matBordeBlanco;

    // Abierto y con algo que agarrar: el jugador ve primero el objeto, no "Cerrar cajon".
    public override bool Disponible
    {
        get
        {
            actualizarSeleccionGlobal();
            bool baseDisponible = !(Abierto && progreso >= 1f && quedaAlgo());
            if (!baseDisponible) return false;
            return cajonMirado == null || cajonMirado == this;
        }
    }
    private bool quedaAlgo()
    {
        return adentro.Exists(o => o != null && o.gameObject.activeInHierarchy);
    }

    public override string TextoAccion => $"{(Abierto ? "Cerrar" : "Abrir")} <color=#FFDFA0>{nombre}</color>";

    private void Awake()
    {
        cerrado = transform.localPosition;
        MeshFilter mf = GetComponent<MeshFilter>();
        Vector3 dir = Vector3.zero;
        if (mf != null && mf.sharedMesh != null)
        {
            dir = transform.TransformDirection(-mf.sharedMesh.bounds.center);
        }

        dir = Vector3.ProjectOnPlane(dir, Vector3.up);
        if (dir.sqrMagnitude < 1e-6f)
        {
            dir = -transform.forward;
        }

        // en el espacio del padre, porque movemos localPosition
        afuera = transform.parent != null ? transform.parent.InverseTransformDirection(dir.normalized) : dir.normalized;
    }

    private void Start()
    {
        // Lo que se puso adentro del cajon se hace su hijo, para que salga con el.
        Renderer r = GetComponent<Renderer>();
        if (r == null)
        {
            return;
        }

        Bounds caja = r.bounds;
        foreach (ObjetoRecogible o in FindObjectsByType<ObjetoRecogible>(FindObjectsInactive.Include))
        {
            if (o.GetComponentInParent<Cajon>() != null && !o.transform.IsChildOf(transform))
            {
                continue; // ya es de otro cajon
            }

            Vector3 centro = o.transform.position;
            Renderer ro = o.GetComponentInChildren<Renderer>();
            if (ro != null)
            {
                centro = ro.bounds.center;
            }

            if (!contiene(caja, centro))
            {
                continue;
            }

            // Cajones apilados (escritorios): si el objeto tambien cae en otro cajon cuyo centro le queda
            // mas cerca, es de ese otro (asi lo del cajon de enmedio no se lo queda el de abajo).
            if (hayOtroMasCerca(caja, centro))
            {
                continue;
            }

            o.transform.SetParent(transform, true);
            adentro.Add(o);
        }

        if (adentro.Count > 0)
        {
            Debug.Log($"[Goldy Pond] {name}: adentro tiene {string.Join(", ", adentro.ConvertAll(o => o.name))}");
        }

        esconderObjetos(true);
        crearBordeBlanco();
    }

    // Dentro de la huella del cajon (con 3 cm de margen) y a su altura (puede sobresalir un poco arriba).
    private static bool contiene(Bounds caja, Vector3 centro)
    {
        return centro.x > caja.min.x - 0.03f && centro.x < caja.max.x + 0.03f
               && centro.z > caja.min.z - 0.03f && centro.z < caja.max.z + 0.03f
               && centro.y > caja.min.y - 0.05f && centro.y < caja.max.y + 0.2f;
    }

    private bool hayOtroMasCerca(Bounds caja, Vector3 centro)
    {
        float miDistancia = Mathf.Abs(caja.center.y - centro.y);
        foreach (Cajon otro in FindObjectsByType<Cajon>(FindObjectsInactive.Include))
        {
            if (otro == this)
            {
                continue;
            }

            Renderer r = otro.GetComponent<Renderer>();
            if (r == null || !contiene(r.bounds, centro))
            {
                continue;
            }

            if (Mathf.Abs(r.bounds.center.y - centro.y) < miDistancia)
            {
                return true;
            }
        }

        return false;
    }

    // Con el cajon cerrado lo de adentro no se puede agarrar.
    private void esconderObjetos(bool esconder)
    {
        foreach (ObjetoRecogible o in adentro)
        {
            if (o != null)
            {
                foreach (Collider c in o.GetComponentsInChildren<Collider>(true))
                {
                    c.enabled = !esconder;
                }
            }
        }
    }

    public override bool interactuar(Transform jugador)
    {
        Abierto = !Abierto;
        if (Abierto)
        {
            esconderObjetos(false);
        }

        desde = actual;
        hasta = Abierto ? distancia : 0f;
        progreso = 0f;
        return true;
    }

    private void Update()
    {
        actualizarSeleccionGlobal();

        if (objBorde != null)
        {
            bool baseDisponible = !(Abierto && progreso >= 1f && quedaAlgo());
            bool mostrar = (cajonMirado == this) && baseDisponible;
            if (objBorde.activeSelf != mostrar)
            {
                objBorde.SetActive(mostrar);
            }
        }
            
        if (progreso >= 1f)
        {
            return;
        }

        progreso = Mathf.Min(1f, progreso + Time.deltaTime / duracion);
        float t = progreso * progreso * (3f - 2f * progreso);
        actual = Mathf.Lerp(desde, hasta, t);
        transform.localPosition = cerrado + afuera * actual;
        if (progreso >= 1f && !Abierto)
        {
            esconderObjetos(true);
        }
    }

    private LineRenderer lineaBorde;
    private static readonly System.Collections.Generic.List<Cajon> todosLosCajones = new System.Collections.Generic.List<Cajon>();

    private void OnEnable()
    {
        if (!todosLosCajones.Contains(this)) todosLosCajones.Add(this);
    }

    private void OnDisable()
    {
        todosLosCajones.Remove(this);
        if (cajonMirado == this) cajonMirado = null;
    }

    // Calcula con precision matematica que rectangulo frontal de cajon cruza el centro de la camara
    private static void actualizarSeleccionGlobal()
    {
        if (ultimoFrameRaycast == Time.frameCount) return;
        ultimoFrameRaycast = Time.frameCount;
        cajonMirado = null;

        Camera cam = Camera.main;
        if (cam == null) return;

        Ray rayo = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float mejorDistancia = 3.2f;

        for (int i = 0; i < todosLosCajones.Count; i++)
        {
            Cajon c = todosLosCajones[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;

            bool baseDisponible = !(c.Abierto && c.progreso >= 1f && c.quedaAlgo());
            if (!baseDisponible) continue;

            MeshFilter mf = c.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            // Transformamos el rayo de la camara al espacio local del cajon para interseccion exacta con su tapa frontal
            Ray rayoLocal = new Ray(
                c.transform.InverseTransformPoint(rayo.origin),
                c.transform.InverseTransformDirection(rayo.direction)
            );

            Bounds b = mf.sharedMesh.bounds;
            // Expandimos un poquito los bordes para que sea facil apuntar sin salirse
            b.Expand(new Vector3(0.015f, 0.015f, 0.02f));

            if (b.IntersectRay(rayoLocal, out float distLocal))
            {
                Vector3 impactoMundo = c.transform.TransformPoint(rayoLocal.GetPoint(distLocal));
                float distMundo = Vector3.Distance(rayo.origin, impactoMundo);
                if (distMundo < mejorDistancia)
                {
                    mejorDistancia = distMundo;
                    cajonMirado = c;
                }
            }
        }
    }

    private static Texture2D crearTexturaDifuminada()
    {
        int alto = 32;
        Texture2D tex = new Texture2D(1, alto, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < alto; y++)
        {
            // 0 en los bordes superior/inferior, 1 en el centro de la linea (degradado suave)
            float t = (y / (float)(alto - 1)) * 2f - 1f;
            float alfa = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(t)), 1.8f);
            tex.SetPixel(0, y, new Color(1f, 1f, 1f, alfa));
        }
        tex.Apply();
        return tex;
    }

    private void crearBordeBlanco()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            return;
        }

        if (matBordeBlanco == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            matBordeBlanco = new Material(shader);
            matBordeBlanco.mainTexture = crearTexturaDifuminada();
            matBordeBlanco.color = new Color(1f, 1f, 1f, 0.9f);
            if (matBordeBlanco.HasProperty("_BaseColor"))
            {
                matBordeBlanco.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.9f));
            }
            if (matBordeBlanco.HasProperty("_Surface"))
            {
                matBordeBlanco.SetFloat("_Surface", 1f); // Transparente
            }
        }

        Bounds b = mf.sharedMesh.bounds;
        Vector3 dirFrente = afuera.normalized;

        float ax = Mathf.Abs(dirFrente.x);
        float ay = Mathf.Abs(dirFrente.y);
        float az = Mathf.Abs(dirFrente.z);

        Vector3[] esquinas = new Vector3[4];
        float margen = 0.005f;

        if (az >= ax && az >= ay)
        {
            float z = dirFrente.z >= 0 ? b.max.z + margen : b.min.z - margen;
            esquinas[0] = new Vector3(b.min.x, b.min.y, z);
            esquinas[1] = new Vector3(b.max.x, b.min.y, z);
            esquinas[2] = new Vector3(b.max.x, b.max.y, z);
            esquinas[3] = new Vector3(b.min.x, b.max.y, z);
        }
        else if (ax >= ay && ax >= az)
        {
            float x = dirFrente.x >= 0 ? b.max.x + margen : b.min.x - margen;
            esquinas[0] = new Vector3(x, b.min.y, b.min.z);
            esquinas[1] = new Vector3(x, b.min.y, b.max.z);
            esquinas[2] = new Vector3(x, b.max.y, b.max.z);
            esquinas[3] = new Vector3(x, b.max.y, b.min.z);
        }
        else
        {
            float y = dirFrente.y >= 0 ? b.max.y + margen : b.min.y - margen;
            esquinas[0] = new Vector3(b.min.x, y, b.min.z);
            esquinas[1] = new Vector3(b.max.x, y, b.min.z);
            esquinas[2] = new Vector3(b.max.x, y, b.max.z);
            esquinas[3] = new Vector3(b.min.x, y, b.max.z);
        }
        
        objBorde = new GameObject("BordeSeleccion");
        objBorde.transform.SetParent(transform, false);
        lineaBorde = objBorde.AddComponent<LineRenderer>();
        lineaBorde.useWorldSpace = false;
        lineaBorde.loop = true;
        lineaBorde.positionCount = 4;
        lineaBorde.SetPositions(esquinas);

        lineaBorde.startWidth = Mathf.Max(0.018f, grosorBorde * 3f);
        lineaBorde.endWidth = lineaBorde.startWidth;
        lineaBorde.numCornerVertices = 4;
        lineaBorde.sharedMaterial = matBordeBlanco;
        lineaBorde.startColor = new Color(1f, 1f, 1f, 0.9f);
        lineaBorde.endColor = new Color(1f, 1f, 1f, 0.9f);
        lineaBorde.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineaBorde.receiveShadows = false;
        objBorde.SetActive(false);
    }
}