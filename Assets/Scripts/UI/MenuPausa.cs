using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu de pausa. Se crea solo (no hay que ponerlo en ninguna escena) y funciona en cualquier
// escena donde este el jugador en primera persona (Aldea, Subterraneo, Laberinto).
// - Esc pausa el juego: se congela el tiempo, se pausa el sonido y aparece el menu.
// - Esc otra vez (o el boton Reanudar) regresa al juego.
// - Sliders de volumen: General, Musica y ambiente, Efectos (se guardan con PlayerPrefs).
// - Menu principal y Salir del juego.
// No se abre si hay una cinematica (tiempo congelado), un dialogo o un panel de lectura abierto.
public class MenuPausa : MonoBehaviour
{
    public static MenuPausa Instancia { get; private set; }
    public static bool Abierto { get; private set; }

    // Verdadero mientras el menu esta abierto y el cuadro en que se cerro,
    // para que la misma tecla Esc no vuelva a soltar el cursor en JugadorPrimeraPersona.
    public static bool BloqueaCursor => Abierto || Time.frameCount == cuadroCerrado;

    private const string ESCENA_MENU = "MenuPrincipal";
    private const string CLAVE_GENERAL = "GoldyPond_VolumenGeneral";

    private static readonly Color Crema = new Color32(0xF4, 0xE9, 0xD2, 0xFF);
    private static readonly Color Oro = new Color32(0xE8, 0xC4, 0x78, 0xFF);
    private static readonly Color Vino = new Color32(0x6E, 0x1F, 0x35, 0xFF);
    private static readonly Color Panel = new Color(0.075f, 0.05f, 0.14f, 1f);

    private static int cuadroCerrado = -1;

    private GameObject raiz;
    private CanvasGroup grupo;
    private RectTransform hoja;
    private float abiertoDesde;
    private bool mirarAntes;
    private Font fuenteTitulo, fuenteTexto;
    private Sprite redondo, circulo, vineta;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void inicializarAutomatico()
    {
        Abierto = false;
        AudioListener.volume = PlayerPrefs.GetFloat(CLAVE_GENERAL, 1f);
        if (Instancia != null)
        {
            return;
        }

        GameObject go = new GameObject("Menu de pausa");
        DontDestroyOnLoad(go);
        Instancia = go.AddComponent<MenuPausa>();
        Instancia.construirUI();
        SceneManager.sceneLoaded += (_, __) => Instancia.alCambiarEscena();
    }

    private void alCambiarEscena()
    {
        // Si se cambia de escena con el menu abierto, se deja todo normal.
        if (Abierto)
        {
            cerrar(false);
        }
    }

    // ------------------- ABRIR Y CERRAR ------------------------------

    private void Update()
    {
        Keyboard teclado = Keyboard.current;
        Gamepad control = Gamepad.current;
        bool esc = (teclado != null && teclado.escapeKey.wasPressedThisFrame)
                || (control != null && control.startButton.wasPressedThisFrame);

        if (Abierto)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - abiertoDesde) / 0.18f);
            float suave = 1f - Mathf.Pow(1f - k, 3f);
            grupo.alpha = suave;
            hoja.localScale = Vector3.one * Mathf.Lerp(0.95f, 1f, suave);

            if (esc && Time.frameCount != cuadroAbierto)
            {
                cerrar(true);
            }
            return;
        }

        if (esc && sePuedePausar())
        {
            abrir();
        }
    }

    private int cuadroAbierto = -1;

    private static bool sePuedePausar()
    {
        return JugadorPrimeraPersona.Instancia != null
            && SceneManager.GetActiveScene().name != ESCENA_MENU
            && Time.timeScale > 0f                 // cinematica en curso (caida del jefe, retumbe...)
            && !PanelLectura.Bloqueando
            && !SistemaDialogos.EnDialogo;
    }

    private void abrir()
    {
        Abierto = true;
        cuadroAbierto = Time.frameCount;
        abiertoDesde = Time.unscaledTime;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        JugadorPrimeraPersona j = JugadorPrimeraPersona.Instancia;
        if (j != null)
        {
            mirarAntes = j.BloquearMirar;
            j.BloquearMirar = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        asegurarEventSystem();
        grupo.alpha = 0f;
        raiz.SetActive(true);
    }

    private void cerrar(bool volverAlJuego)
    {
        Abierto = false;
        cuadroCerrado = Time.frameCount;
        raiz.SetActive(false);
        Time.timeScale = 1f;
        AudioListener.pause = false;

        JugadorPrimeraPersona j = JugadorPrimeraPersona.Instancia;
        if (j != null)
        {
            j.BloquearMirar = mirarAntes;
        }

        if (volverAlJuego)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // ------------------- BOTONES ------------------------------

    private void reanudar()
    {
        cerrar(true);
    }

    private void irAlMenu()
    {
        cerrar(false);
        EstadoJuego.nuevaPartida();
        SceneManager.LoadScene(ESCENA_MENU);
    }

    private void salirDelJuego()
    {
        cerrar(false);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void asegurarEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        // Se queda con la escena actual (si cambia de escena, la nueva trae el suyo o se crea otro).
        es.transform.SetParent(null);
    }

    // ------------------- CONSTRUCCION DE LA INTERFAZ ------------------------------

    private void construirUI()
    {
        fuenteTitulo = Resources.Load<Font>("Fuentes/NotoSerifDisplay-Bold");
        fuenteTexto = Resources.Load<Font>("Fuentes/NotoSerifDisplay-SemiBold");
        Font respaldo = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fuenteTitulo == null) fuenteTitulo = respaldo;
        if (fuenteTexto == null) fuenteTexto = respaldo;
        redondo = crearSpriteRedondo(128, 28f);
        circulo = crearSpriteRedondo(64, 32f);
        vineta = crearSpriteVineta();

        raiz = new GameObject("Lienzo pausa", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        raiz.transform.SetParent(transform, false);
        Canvas canvas = raiz.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 6000;     // encima de todo lo demas (HUD, orillas, notificaciones)
        CanvasScaler escalador = raiz.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920, 1080);
        escalador.matchWidthOrHeight = 0.5f;
        grupo = raiz.AddComponent<CanvasGroup>();

        // Velo oscuro sobre el juego, mas oscuro en las orillas.
        Image velo = imagen("Velo", raiz.transform, null, new Color(0.03f, 0.015f, 0.07f, 0.55f));
        estirar(velo.rectTransform);
        Image orillas = imagen("Orillas", raiz.transform, vineta, new Color(0.02f, 0.01f, 0.05f, 0.85f));
        estirar(orillas.rectTransform);
        orillas.raycastTarget = false;

        // Hoja central con marco dorado fino (dos capas: marco y relleno).
        Image marco = imagen("Marco", raiz.transform, redondo, new Color(Oro.r, Oro.g, Oro.b, 0.65f));
        marco.type = Image.Type.Sliced;
        hoja = marco.rectTransform;
        hoja.sizeDelta = new Vector2(640, 800);
        Image fondo = imagen("Hoja", hoja, redondo, Panel);
        fondo.type = Image.Type.Sliced;
        estirar(fondo.rectTransform);
        fondo.rectTransform.offsetMin = new Vector2(2, 2);
        fondo.rectTransform.offsetMax = new Vector2(-2, -2);
        texto("Titulo", hoja, "Pausa", fuenteTitulo, 80, Oro, new Vector2(0, 312), new Vector2(560, 110));
        adorno(hoja, new Vector2(0, 248), 150f);

        boton("Reanudar", hoja, new Vector2(0, 178), true, reanudar);

        Text etiquetaVolumen = texto("Volumen", hoja, "VOLUMEN", fuenteTexto, 21, new Color(Oro.r, Oro.g, Oro.b, 0.85f), new Vector2(0, 98), new Vector2(500, 34));
        separador(hoja, new Vector2(-170, 98), 120f);
        separador(hoja, new Vector2(170, 98), 120f);
        deslizador("General", hoja, new Vector2(0, 44), AudioListener.volume, v =>
        {
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(CLAVE_GENERAL, v);
            PlayerPrefs.Save();
        });
        deslizador("Música y ambiente", hoja, new Vector2(0, -20), ConfiguracionSonido.VolumenJuego, v => ConfiguracionSonido.VolumenJuego = v);
        deslizador("Efectos", hoja, new Vector2(0, -84), ConfiguracionSonido.VolumenAnimacion, v => ConfiguracionSonido.VolumenAnimacion = v);

        separador(hoja, new Vector2(0, -132), 440f);
        boton("Menú principal", hoja, new Vector2(0, -190), false, irAlMenu);
        boton("Salir del juego", hoja, new Vector2(0, -268), false, salirDelJuego);

        texto("Ayuda", hoja, "Presiona  Esc  para volver al juego", fuenteTexto, 20, new Color(Crema.r, Crema.g, Crema.b, 0.5f), new Vector2(0, -350), new Vector2(560, 30));

        // Letras nitidas (TextMeshPro) y el titulo de la seccion con letras separadas.
        TextosNitidos.convertir(raiz);
        TMPro.TextMeshProUGUI tmp = TextosNitidos.copiaDe(etiquetaVolumen);
        if (tmp != null)
        {
            tmp.characterSpacing = 18f;
        }

        raiz.SetActive(false);
    }

    private void boton(string etiqueta, Transform padre, Vector2 pos, bool principal, UnityEngine.Events.UnityAction accion)
    {
        Vector2 tam = new Vector2(principal ? 420 : 380, principal ? 74 : 62);

        // Marco (fino) + relleno: se ve limpio a cualquier resolucion, a diferencia del efecto Outline.
        Image borde = imagen("Boton " + etiqueta, padre, redondo, principal ? new Color(Oro.r, Oro.g, Oro.b, 0.95f) : new Color(Crema.r, Crema.g, Crema.b, 0.32f));
        borde.type = Image.Type.Sliced;
        borde.pixelsPerUnitMultiplier = 2.2f;
        borde.rectTransform.anchoredPosition = pos;
        borde.rectTransform.sizeDelta = tam;

        Image relleno = imagen("Relleno", borde.transform, redondo, Color.white);
        relleno.type = Image.Type.Sliced;
        relleno.pixelsPerUnitMultiplier = 2.2f;
        estirar(relleno.rectTransform);
        relleno.rectTransform.offsetMin = new Vector2(2, 2);
        relleno.rectTransform.offsetMax = new Vector2(-2, -2);

        Button b = borde.gameObject.AddComponent<Button>();
        b.targetGraphic = relleno;
        ColorBlock c = b.colors;
        // El color del boton lo pone el ColorBlock (el relleno es blanco).
        c.normalColor = principal ? Vino : new Color(0.10f, 0.065f, 0.17f, 1f);
        c.highlightedColor = principal ? new Color(0.56f, 0.18f, 0.29f) : new Color(0.20f, 0.14f, 0.30f, 1f);
        c.pressedColor = principal ? new Color(0.36f, 0.09f, 0.17f) : new Color(0.26f, 0.19f, 0.37f, 1f);
        c.selectedColor = c.normalColor;
        c.colorMultiplier = 1f;
        c.fadeDuration = 0.08f;
        b.colors = c;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(accion);
        borde.gameObject.AddComponent<EfectoBotonMenu>();

        texto("Texto", borde.transform, etiqueta, principal ? fuenteTitulo : fuenteTexto, principal ? 38 : 30, Crema, new Vector2(0, 1), tam);
    }

    private void deslizador(string etiqueta, Transform padre, Vector2 pos, float valor, System.Action<float> alCambiar)
    {
        GameObject fila = new GameObject("Volumen " + etiqueta, typeof(RectTransform));
        fila.transform.SetParent(padre, false);
        RectTransform rf = (RectTransform)fila.transform;
        rf.anchoredPosition = pos;
        rf.sizeDelta = new Vector2(500, 50);

        Text t = texto("Etiqueta", rf, etiqueta, fuenteTexto, 24, Crema, new Vector2(-140, 0), new Vector2(220, 40));
        t.alignment = TextAnchor.MiddleLeft;
        Text porcentaje = texto("Porcentaje", rf, "", fuenteTexto, 22, new Color(Oro.r, Oro.g, Oro.b, 0.9f), new Vector2(222, 0), new Vector2(64, 40));
        porcentaje.alignment = TextAnchor.MiddleRight;

        GameObject go = new GameObject("Slider", typeof(RectTransform));
        go.transform.SetParent(rf, false);
        RectTransform rs = (RectTransform)go.transform;
        rs.anchoredPosition = new Vector2(92, 0);
        rs.sizeDelta = new Vector2(180, 30);

        Image riel = imagen("Riel", rs, redondo, new Color(1f, 1f, 1f, 0.13f));
        riel.type = Image.Type.Sliced;
        riel.pixelsPerUnitMultiplier = 8f;
        estirar(riel.rectTransform);
        riel.rectTransform.offsetMin = new Vector2(0, 11);
        riel.rectTransform.offsetMax = new Vector2(0, -11);

        RectTransform areaRelleno = vacio("Area relleno", rs);
        estirar(areaRelleno);
        areaRelleno.offsetMin = new Vector2(0, 11);
        areaRelleno.offsetMax = new Vector2(-6, -11);
        Image relleno = imagen("Relleno", areaRelleno, redondo, Oro);
        relleno.type = Image.Type.Sliced;
        relleno.pixelsPerUnitMultiplier = 8f;
        estirar(relleno.rectTransform);

        RectTransform areaPerilla = vacio("Area perilla", rs);
        estirar(areaPerilla);
        areaPerilla.offsetMin = new Vector2(12, 0);
        areaPerilla.offsetMax = new Vector2(-12, 0);
        // Perilla redonda: aro dorado y centro crema.
        Image aro = imagen("Perilla", areaPerilla, circulo, Oro);
        aro.rectTransform.anchorMin = new Vector2(0f, 0f);
        aro.rectTransform.anchorMax = new Vector2(0f, 1f);
        aro.rectTransform.sizeDelta = new Vector2(26, -4);   // 26 x 26 (el alto sale del area de 30)
        Image centro = imagen("Centro", aro.transform, circulo, Crema);
        estirar(centro.rectTransform);
        centro.rectTransform.offsetMin = new Vector2(4, 4);
        centro.rectTransform.offsetMax = new Vector2(-4, -4);
        centro.raycastTarget = false;

        Slider s = go.AddComponent<Slider>();
        s.fillRect = relleno.rectTransform;
        s.handleRect = aro.rectTransform;
        s.targetGraphic = centro;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock c = s.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(1f, 0.92f, 0.75f);
        c.pressedColor = Oro;
        s.colors = c;
        s.SetValueWithoutNotify(valor);
        porcentaje.text = Mathf.RoundToInt(valor * 100f) + "%";
        s.onValueChanged.AddListener(v =>
        {
            porcentaje.text = Mathf.RoundToInt(v * 100f) + "%";
            alCambiar(v);
        });
    }

    // Linea - rombo - linea, como en el titulo del menu principal.
    private void adorno(Transform padre, Vector2 pos, float largo)
    {
        separador(padre, pos + new Vector2(-(largo / 2 + 16), 0), largo);
        separador(padre, pos + new Vector2(largo / 2 + 16, 0), largo);
        Image rombo = imagen("Rombo", padre, null, Oro);
        rombo.rectTransform.anchoredPosition = pos;
        rombo.rectTransform.sizeDelta = new Vector2(10, 10);
        rombo.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        rombo.raycastTarget = false;
    }

    private void separador(Transform padre, Vector2 pos, float largo)
    {
        Image linea = imagen("Linea", padre, null, new Color(Oro.r, Oro.g, Oro.b, 0.5f));
        linea.rectTransform.anchoredPosition = pos;
        linea.rectTransform.sizeDelta = new Vector2(largo, 2);
        linea.raycastTarget = false;
    }

    // ------------------- AYUDANTES ------------------------------

    private static Image imagen(string nombre, Transform padre, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(padre, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = true;
        return img;
    }

    private static RectTransform vacio(string nombre, Transform padre)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        return (RectTransform)go.transform;
    }

    private static Text texto(string nombre, Transform padre, string contenido, Font fuente, int tamano, Color color, Vector2 pos, Vector2 tam)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(padre, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = tam;
        Text t = go.GetComponent<Text>();
        t.text = contenido;
        t.font = fuente;
        t.fontSize = tamano;
        t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Rectangulo blanco con esquinas redondeadas y orillas suavizadas (se estira con 9-slice).
    // Con radio = mitad del tamano sale un circulo.
    private static Sprite crearSpriteRedondo(int n, float radio)
    {
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radio, n - radio);
                float cy = Mathf.Clamp(y + 0.5f, radio, n - radio);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radio - d + 0.5f) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        float b = Mathf.Min(radio + 2f, n / 2f - 1f);
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    // Centro transparente y orillas oscuras (se estira a toda la pantalla).
    private static Sprite crearSpriteVineta()
    {
        const int N = 128;
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[N * N];
        for (int y = 0; y < N; y++)
        {
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v) / 1.414f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
    }
}
