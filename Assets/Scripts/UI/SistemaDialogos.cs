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
        public string personaje = "Emma";
        public Sprite retrato;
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
    private Image imgRetrato;
    private Text txtNombre;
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
        txtNombre.text = actual.personaje;
        textoActualCompleto = actual.texto;

        if (actual.retrato != null)
        {
            imgRetrato.sprite = actual.retrato;
            imgRetrato.color = Color.white;
        }
        else
        {
            imgRetrato.sprite = null;
            imgRetrato.color = Color.black;
        }

        // Si la linea tiene un clip de audio propio (ej. una frase hablada), lo reproduce una vez al iniciar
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

        Color fondoOscuro = new Color(0.11f, 0.08f, 0.06f, 0.95f);
        Color bordeDorado = new Color(0.85f, 0.72f, 0.48f, 1f);
        Font fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fuente == null) fuente = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (fuente == null) fuente = Font.CreateDynamicFontFromOSFont("Arial", 22);

        panelRaiz = new GameObject("ContenedorDialogo", typeof(RectTransform));
        panelRaiz.transform.SetParent(transform, false);
        RectTransform rtCont = (RectTransform)panelRaiz.transform;
        rtCont.anchorMin = new Vector2(0.5f, 0f);
        rtCont.anchorMax = new Vector2(0.5f, 0f);
        rtCont.pivot = new Vector2(0.5f, 0f);
        rtCont.anchoredPosition = new Vector2(0f, 36f);
        rtCont.sizeDelta = new Vector2(960f, 200f);

        // 1. Cuadro del retrato (izquierda)
        GameObject marcoRetrato = crearCaja("MarcoRetrato", panelRaiz.transform, new Vector2(0f, 0f), new Vector2(190f, 190f), Color.black, bordeDorado);
        GameObject objRetrato = new GameObject("Retrato", typeof(RectTransform), typeof(Image));
        objRetrato.transform.SetParent(marcoRetrato.transform, false);
        RectTransform rtRet = (RectTransform)objRetrato.transform;
        rtRet.anchorMin = Vector2.zero; rtRet.anchorMax = Vector2.one;
        rtRet.offsetMin = new Vector2(6f, 6f); rtRet.offsetMax = new Vector2(-6f, -6f);
        imgRetrato = objRetrato.GetComponent<Image>();
        imgRetrato.preserveAspect = true;

        // 2. Etiqueta superior del nombre
        GameObject cajaNombre = crearCaja("CajaNombre", panelRaiz.transform, new Vector2(195f, 142f), new Vector2(240f, 44f), fondoOscuro, bordeDorado);
        txtNombre = crearTexto("TxtNombre", cajaNombre.transform, fuente, 22, TextAnchor.MiddleLeft, new Vector2(14f, 0f), new Vector2(-10f, 0f));
        txtNombre.fontStyle = FontStyle.Bold;

        // 3. Caja principal de dialogo
        GameObject cajaTexto = crearCaja("CajaTexto", panelRaiz.transform, new Vector2(195f, 0f), new Vector2(765f, 144f), fondoOscuro, bordeDorado);
        txtCuerpo = crearTexto("TxtCuerpo", cajaTexto.transform, fuente, 22, TextAnchor.UpperLeft, new Vector2(20f, 16f), new Vector2(-24f, -16f));

        // 4. Indicador "[E]" en la esquina inferior derecha
        indicadorAvance = new GameObject("IndicadorE", typeof(RectTransform), typeof(Image), typeof(Outline));
        indicadorAvance.transform.SetParent(cajaTexto.transform, false);
        RectTransform rtInd = (RectTransform)indicadorAvance.transform;
        rtInd.anchorMin = new Vector2(1f, 0f); rtInd.anchorMax = new Vector2(1f, 0f);
        rtInd.pivot = new Vector2(1f, 0f);
        rtInd.anchoredPosition = new Vector2(-14f, 12f);
        rtInd.sizeDelta = new Vector2(34f, 28f);
        indicadorAvance.GetComponent<Image>().color = bordeDorado;
        Outline olInd = indicadorAvance.GetComponent<Outline>();
        olInd.effectColor = Color.black;
        olInd.effectDistance = new Vector2(1.5f, 1.5f);

        Text txtInd = crearTexto("LetraE", indicadorAvance.transform, fuente, 18, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
        txtInd.text = "E";
        txtInd.fontStyle = FontStyle.Bold;
        txtInd.color = fondoOscuro;

        panelRaiz.SetActive(false);
    }

    private GameObject crearCaja(string nombre, Transform padre, Vector2 pos, Vector2 tam, Color relleno, Color borde)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform), typeof(Image), typeof(Outline));
        go.transform.SetParent(padre, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = pos;
        rt.sizeDelta = tam;
        go.GetComponent<Image>().color = relleno;
        Outline ol = go.GetComponent<Outline>();
        ol.effectColor = borde;
        ol.effectDistance = new Vector2(2.5f, 2.5f);
        return go;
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
        return t;
    }
}