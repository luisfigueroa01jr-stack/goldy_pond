using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class SistemaDialogos : MonoBehaviour
{
    [Serializable]
    public class LineaDialogo
    {
        [TextArea(2, 5)]
        public string texto;
        [Tooltip("Opcional: clip de voz o efecto especifico para esta linea.")]
        public AudioClip sonidoLinea;
    }

    public static SistemaDialogos Instancia { get; private set; }
    public static bool EnDialogo { get; private set; }

    [Header("Ajustes de Texto y Sonido")]
    public float velocidadEscritura = 0.03f;
    [Tooltip("Sonido corto tipo maquina de escribir o voz por defecto.")]
    public AudioClip sonidoLetraDefecto;
    [Range(0f, 1f)] public float volumenSonido = 0.6f;

    private GameObject panelRaiz;
    private Text txtCuerpo;
    private GameObject indicadorAvance;
    private AudioSource fuenteAudio;

    private readonly Queue<LineaDialogo> cola = new Queue<LineaDialogo>();
    private Coroutine rutinaEscribir;
    private string textoActualCompleto;
    private bool escribiendo;
    private Action alTerminarCallback;
    private int frameInicio = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void inicializarAutomatico()
    {
        EnDialogo = false;
        if (Instancia != null) return;
        GameObject go = new GameObject("SistemaDialogos");
        DontDestroyOnLoad(go);
        Instancia = go.AddComponent<SistemaDialogos>();
        Instancia.construirUI();
    }

    private void Update()
    {
        if (!EnDialogo || Time.frameCount <= frameInicio) return;

        bool avanzar = (Keyboard.current != null && (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
                       || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        if (avanzar)
        {
            if (escribiendo)
            {
                if (rutinaEscribir != null) StopCoroutine(rutinaEscribir);
                txtCuerpo.text = textoActualCompleto;
                escribiendo = false;
                indicadorAvance.SetActive(true);
            }
            else
            {
                mostrarSiguiente();
            }
        }
    }

    public static void iniciar(IEnumerable<LineaDialogo> lineas, AudioClip sonidoDefecto = null, float volumen = 0.6f, Action alTerminar = null)
    {
        if (Instancia == null) inicializarAutomatico();
        if (sonidoDefecto != null) Instancia.sonidoLetraDefecto = sonidoDefecto;
        Instancia.volumenSonido = volumen;
        Instancia.comenzar(lineas, alTerminar);
    }

    private void comenzar(IEnumerable<LineaDialogo> lineas, Action alTerminar)
    {
        cola.Clear();
        foreach (LineaDialogo l in lineas)
        {
            cola.Enqueue(l);
        }

        if (cola.Count == 0) return;

        alTerminarCallback = alTerminar;
        EnDialogo = true;
        frameInicio = Time.frameCount;
        panelRaiz.SetActive(true);

        if (JugadorPrimeraPersona.Instancia != null)
        {
            JugadorPrimeraPersona.Instancia.enabled = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        mostrarSiguiente();
    }

    private void mostrarSiguiente()
    {
        if (cola.Count == 0)
        {
            cerrar();
            return;
        }

        LineaDialogo actual = cola.Dequeue();
        textoActualCompleto = actual.texto;

        if (actual.sonidoLinea != null && fuenteAudio != null)
        {
            fuenteAudio.Stop();
            fuenteAudio.pitch = 1f;
            fuenteAudio.PlayOneShot(actual.sonidoLinea, volumenSonido * ConfiguracionSonido.VolumenJuego);
        }

        if (rutinaEscribir != null) StopCoroutine(rutinaEscribir);
        rutinaEscribir = StartCoroutine(escribirTexto(actual.texto, actual.sonidoLinea == null));
    }

    private IEnumerator escribirTexto(string frase, bool usarSonidoPorLetra)
    {
        escribiendo = true;
        indicadorAvance.SetActive(false);
        txtCuerpo.text = "";
        int contadorLetras = 0;

        foreach (char c in frase)
        {
            txtCuerpo.text += c;

            if (usarSonidoPorLetra && sonidoLetraDefecto != null && fuenteAudio != null && !char.IsWhiteSpace(c))
            {
                contadorLetras++;
                if (contadorLetras % 2 == 1)
                {
                    fuenteAudio.pitch = UnityEngine.Random.Range(0.95f, 1.06f);
                    fuenteAudio.PlayOneShot(sonidoLetraDefecto, volumenSonido * ConfiguracionSonido.VolumenJuego);
                }
            }

            yield return new WaitForSecondsRealtime(velocidadEscritura);
        }

        escribiendo = false;
        indicadorAvance.SetActive(true);
    }

    private void cerrar()
    {
        EnDialogo = false;
        panelRaiz.SetActive(false);
        if (fuenteAudio != null) fuenteAudio.Stop();

        if (JugadorPrimeraPersona.Instancia != null)
        {
            JugadorPrimeraPersona.Instancia.enabled = true;
        }
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Action cb = alTerminarCallback;
        alTerminarCallback = null;
        cb?.Invoke();
    }

    // --- PEGAR AQUI (INICIO) ---
    private static Sprite spriteDifuminado;
    private static Sprite spriteCirculo;

    // Genera un sprite 9-slice con bordes suavemente difuminados hacia transparente
    private static Sprite obtenerSpriteDifuminado(int margenDifuminado = 44)
    {
        if (spriteDifuminado != null) return spriteDifuminado;

        int tam = margenDifuminado * 2 + 16;
        Texture2D tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        float m = margenDifuminado;
        for (int y = 0; y < tam; y++)
        {
            for (int x = 0; x < tam; x++)
            {
                float fx = x < m ? (x / m) : (x >= tam - m ? ((tam - 1 - x) / m) : 1f);
                float fy = y < m ? (y / m) : (y >= tam - m ? ((tam - 1 - y) / m) : 1f);

                // Curva suave (smoothstep) en los bordes para que se desvanezca sin lineas duras
                fx = Mathf.Clamp01(fx);
                fy = Mathf.Clamp01(fy);
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, fx * fy));
            }
        }
        tex.Apply();

        Vector4 bordes = new Vector4(margenDifuminado, margenDifuminado, margenDifuminado, margenDifuminado);
        spriteDifuminado = Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, bordes);
        return spriteDifuminado;
    }

    private static Sprite obtenerSpriteCirculo(int tam = 64)
    {
        if (spriteCirculo != null) return spriteCirculo;

        Texture2D tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float centro = (tam - 1) * 0.5f;
        float r = centro - 1f;

        for (int y = 0; y < tam; y++)
        {
            for (int x = 0; x < tam; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(centro, centro));
                float alfa = Mathf.Clamp01(r + 0.5f - dist);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }
        tex.Apply();

        spriteCirculo = Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f));
        return spriteCirculo;
    }

    private void construirUI()
    {
        fuenteAudio = gameObject.AddComponent<AudioSource>();
        fuenteAudio.playOnAwake = false;

        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 920;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        gameObject.AddComponent<GraphicRaycaster>();

        Color moradoSemitransparente = new Color(0.14f, 0.08f, 0.22f, 0.78f);

        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fuente == null) fuente = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (fuente == null) fuente = Font.CreateDynamicFontFromOSFont("Arial", 24);

        panelRaiz = new GameObject("ContenedorDialogo", typeof(RectTransform));
        panelRaiz.transform.SetParent(transform, false);
        RectTransform rtCont = (RectTransform)panelRaiz.transform;
        rtCont.anchorMin = new Vector2(0.5f, 0.5f);
        rtCont.anchorMax = new Vector2(0.5f, 0.5f);
        rtCont.pivot = new Vector2(0.5f, 0.5f);
        rtCont.anchoredPosition = Vector2.zero;
        rtCont.sizeDelta = new Vector2(960f, 200f);

        // Caja morada semitransparente con bordes difuminados
        GameObject cajaTexto = new GameObject("CajaTexto", typeof(RectTransform), typeof(Image));
        cajaTexto.transform.SetParent(panelRaiz.transform, false);
        RectTransform rtCaja = (RectTransform)cajaTexto.transform;
        rtCaja.anchorMin = new Vector2(0.5f, 0.5f);
        rtCaja.anchorMax = new Vector2(0.5f, 0.5f);
        rtCaja.pivot = new Vector2(0.5f, 0.5f);
        rtCaja.anchoredPosition = Vector2.zero;
        rtCaja.sizeDelta = new Vector2(900f, 150f);

        Image imgCaja = cajaTexto.GetComponent<Image>();
        imgCaja.sprite = obtenerSpriteDifuminado(46);
        imgCaja.type = Image.Type.Sliced;
        imgCaja.color = moradoSemitransparente;
        txtCuerpo = crearTexto("TxtCuerpo", cajaTexto.transform, fuente, 24, TextAnchor.MiddleCenter, new Vector2(56f, 22f), new Vector2(-56f, -22f));
        // Indicador circular "E" discreto abajo al centro
        indicadorAvance = new GameObject("IndicadorE", typeof(RectTransform), typeof(Image));
        indicadorAvance.transform.SetParent(panelRaiz.transform, false);
        RectTransform rtInd = (RectTransform)indicadorAvance.transform;
        rtInd.anchorMin = new Vector2(0.5f, 0.5f);
        rtInd.anchorMax = new Vector2(0.5f, 0.5f);
        rtInd.pivot = new Vector2(0.5f, 0.5f);
        rtInd.anchoredPosition = new Vector2(0f, -68f);
        rtInd.sizeDelta = new Vector2(34f, 34f);
        Image imgBtn = indicadorAvance.GetComponent<Image>();
        imgBtn.sprite = obtenerSpriteCirculo();
        imgBtn.color = new Color(0.95f, 0.55f, 0.22f, 0.85f);

        Text txtInd = crearTexto("LetraE", indicadorAvance.transform, fuente, 17, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
        txtInd.text = "E";
        txtInd.fontStyle = FontStyle.Bold;
        txtInd.color = Color.white;

        panelRaiz.SetActive(false);
    }

    private Text crearTexto(string nombre, Transform padre, Font fuente, int tamano, TextAnchor alineacion, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(padre, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = offsetMin; rt.offsetMax = offsetMax;

        Text t = go.GetComponent<Text>();
        t.font = fuente;
        t.fontSize = tamano;
        t.alignment = alineacion;
        t.color = Color.white;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;

        Shadow sombra = go.AddComponent<Shadow>();
        sombra.effectColor = new Color(0.05f, 0.02f, 0.09f, 0.85f);
        sombra.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }
}
