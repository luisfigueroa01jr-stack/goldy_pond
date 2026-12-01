using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

// Marca un objeto como recogible. El jugador (JugadorPrimeraPersona) muestra "(E) Recoger"
// al estar cerca y, al presionar E, lo guarda en la BarraHerramientas y lo oculta de la escena.
// Necesita un Collider en el mismo objeto o en sus hijos.
public class ObjetoRecogible : Interactuable
{
    [Tooltip("Nombre que se muestra y con el que se guarda en la barra (ej. Llave).")]
    public string nombre = "Objeto";
    [Tooltip("Imagen que aparece en la casilla de la barra.")]
    public Sprite icono;
    [Min(1)] public int cantidad = 1;
    [Tooltip("Si ya traes uno igual en la barra, no deja recoger otro hasta que lo uses (ej. el engranaje).")]
    public bool soloUnoALaVez;
    [Tooltip("Lo que sale si intentas recoger otro teniendo ya uno. Vacio = mensaje automatico.")]
    public string mensajeYaTienes = "";

    [Header("Sonido")]
    public AudioClip sonidoAlRecoger;
    [Range(0f, 1f)]
    public float volumenSonido = 0.8f;

    [Header("Sonido Ambiental 3D")]
    public AudioClip sonidoCercania;
    [Range(0f, 1f)]
    public float volumenCercania = 0.6f;
    public float distanciaMinima = 1.5f;
    public float distanciaMaxima = 12f;
    private AudioSource fuenteCercania;

    [Header("Luz Guia Envolvente")]
    public bool activarLuzGuia = true;
    public Color colorLuzGuia = new Color(1f, 0.82f, 0.25f, 1f); // Amarillo calido
    public float radioLuz = 3.5f;
    public float velocidadPulso = 2.2f;

    [Header("Lectura (Solo para Pergamino)")]
    [Tooltip("Imagen con texto que se mostrara al abrir el pergamino. Si se deja vacio, usa 'Icono'.")]
    public Sprite imagenPergamino;

    private static GameObject panelPergamino;
    private static Image imgPergaminoUI;
    private bool leyendoPergamino = false;
    private int frameApertura = -1;

    private Light luzGuia;
    private GameObject objLuzGuia;
    private bool recogido = false;

    private string fallo = "La barra esta llena";
    
    public override string TextoAccion
    {
        get
        {
            bool esPergamino = (!string.IsNullOrEmpty(nombre) && nombre.ToLower().Contains("pergamino"))
                               || gameObject.name.ToLower().Contains("pergamino");
            return esPergamino ? "Leer pergamino" : $"Recoger <color=#FFDFA0>{nombre}</color>";
        }
    }   
    
    public override string MensajeFallo => fallo;

    private void Start()
    {
        if (activarLuzGuia)
        {
            crearLuzGuia();
        }

        if (sonidoCercania != null)
        {
            fuenteCercania = GetComponent<AudioSource>();
            if (fuenteCercania == null)
            {
                fuenteCercania = gameObject.AddComponent<AudioSource>();
            }

            fuenteCercania.clip = sonidoCercania;
            fuenteCercania.loop = true;
            fuenteCercania.playOnAwake = true;
            fuenteCercania.spatialBlend = 1f;
            fuenteCercania.rolloffMode = AudioRolloffMode.Linear;
            fuenteCercania.minDistance = distanciaMinima;
            fuenteCercania.maxDistance = distanciaMaxima;
            fuenteCercania.volume = volumenCercania * ConfiguracionSonido.VolumenJuego;
            fuenteCercania.Play();
        }
    }

    private void Update()
    {
        if (leyendoPergamino)
        {
            if (Time.frameCount > frameApertura && Keyboard.current != null
                && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                cerrarPergamino();
            }
            return;
        }

        if (recogido) return;

        if (luzGuia != null)
        {
            // Oscila suavemente entre 0 y 1
            float pulso = (Mathf.Sin(Time.time * velocidadPulso) + 1f) * 0.5f;
            // La luz puntual ilumina el objeto y el suelo alrededor subiendo y bajando su intensidad
            luzGuia.intensity = Mathf.Lerp(1.5f, 7f, pulso);
        }

        if (fuenteCercania != null && fuenteCercania.isPlaying)
        {
            fuenteCercania.volume = volumenCercania * ConfiguracionSonido.VolumenJuego;
        }
    }

    public override bool interactuar(Transform jugador)
    {
        bool esPergamino = (!string.IsNullOrEmpty(nombre) && nombre.ToLower().Contains("pergamino"))
                           || gameObject.name.ToLower().Contains("pergamino");

        if (esPergamino)
        {
            if (!leyendoPergamino)
            {
                abrirPergamino();
            }
            return true;
        }

        return recogerObjeto();
    }

    private void abrirPergamino()
    {
        Sprite foto = imagenPergamino != null ? imagenPergamino : icono;
        if (foto == null)
        {
            Debug.LogWarning("[Goldy Pond] El Pergamino no tiene asignado un Sprite en 'Imagen Pergamino' ni en 'Icono'.");
            return;
        }

        if (panelPergamino == null)
        {
            GameObject go = new GameObject("VisorPergamino", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 950;

            CanvasScaler cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1280, 720);

            // Fondo oscuro semitransparente
            GameObject fondo = new GameObject("Fondo", typeof(RectTransform), typeof(Image));
            fondo.transform.SetParent(go.transform, false);
            RectTransform rtFondo = (RectTransform)fondo.transform;
            rtFondo.anchorMin = Vector2.zero; rtFondo.anchorMax = Vector2.one;
            rtFondo.offsetMin = rtFondo.offsetMax = Vector2.zero;
            fondo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);

            // Imagen del pergamino centrada
            GameObject imgObj = new GameObject("ImagenPergamino", typeof(RectTransform), typeof(Image));
            imgObj.transform.SetParent(go.transform, false);
            RectTransform rtImg = (RectTransform)imgObj.transform;
            rtImg.anchorMin = new Vector2(0.5f, 0.5f); rtImg.anchorMax = new Vector2(0.5f, 0.5f);
            rtImg.pivot = new Vector2(0.5f, 0.5f);
            rtImg.sizeDelta = new Vector2(720f, 560f);
            imgPergaminoUI = imgObj.GetComponent<Image>();
            imgPergaminoUI.preserveAspect = true;

            panelPergamino = go;
        }

        imgPergaminoUI.sprite = foto;
        panelPergamino.SetActive(true);
        leyendoPergamino = true;
        frameApertura = Time.frameCount;

        if (JugadorPrimeraPersona.Instancia != null)
        {
            JugadorPrimeraPersona.Instancia.enabled = false;
        }
    }

    private void cerrarPergamino()
    {
        leyendoPergamino = false;
        if (panelPergamino != null)
        {
            panelPergamino.SetActive(false);
        }

        if (JugadorPrimeraPersona.Instancia != null)
        {
            JugadorPrimeraPersona.Instancia.enabled = true;
        }
    }

    // Lo guarda en la barra. Devuelve false si la barra esta llena o ya traes uno (soloUnoALaVez).
    public bool recogerObjeto()
    {
        if (recogido) return false;

        BarraHerramientas barra = BarraHerramientas.Instancia;
        if (barra == null)
        {
            return false;
        }

        if (soloUnoALaVez && barra.tieneObjeto(nombre))
        {
            fallo = string.IsNullOrEmpty(mensajeYaTienes)
                ? $"Ya traes un {nombre.ToLower()}. Úsalo primero"
                : mensajeYaTienes;
            return false;
        }

        if (!barra.agregar(nombre, icono, cantidad))
        {
            fallo = "La barra esta llena";
            return false;
        }

        recogido = true;

        // 1. Detenemos el sonido 3D de cercania de inmediato
        if (fuenteCercania != null)
        {
            fuenteCercania.Stop();
            Destroy(fuenteCercania);
        }

        if (sonidoAlRecoger != null)
        {
            AudioSource.PlayClipAtPoint(sonidoAlRecoger, transform.position, volumenSonido * ConfiguracionSonido.VolumenJuego);
        }

        // 2. Destruimos luzGuia de inmediato ANTES de registrarlo en la mano y desactivar el objeto
        if (objLuzGuia != null)
        {
            Destroy(objLuzGuia);
            objLuzGuia = null;
            luzGuia = null;
        }

        ObjetoEnMano.registrar(nombre, gameObject);
        EstadoJuego.marcarRecogido(gameObject);

        // 3. Ocultamos el objeto limpiamente
        gameObject.SetActive(false);

        return true;
    }

    private void crearLuzGuia()
    {
        Vector3 centroMundo = transform.position;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds limites = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                limites.Encapsulate(renderers[i].bounds);
            }
            centroMundo = limites.center;
        }

        // Creamos un objeto limpio solo con la luz puntual (sin malla 3D opaca que tape el objeto)
        objLuzGuia = new GameObject("luzGuia");
        objLuzGuia.transform.SetParent(transform);
        // La elevamos apenas 15 cm sobre el centro para que bañe todo el objeto y el suelo sin meterse dentro del suelo
        objLuzGuia.transform.position = centroMundo + Vector3.up * 0.15f;

        luzGuia = objLuzGuia.AddComponent<Light>();
        luzGuia.type = LightType.Point;
        luzGuia.color = colorLuzGuia;
        luzGuia.range = radioLuz;
        luzGuia.intensity = 4f;
        luzGuia.shadows = LightShadows.None;
    }
}
