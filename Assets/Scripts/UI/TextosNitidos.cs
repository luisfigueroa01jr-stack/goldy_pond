using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// Cambia los textos "viejos" de Unity (UnityEngine.UI.Text, se ven borrosos al escalar)
// por TextMeshPro, que dibuja las letras con campos de distancia (SDF) y se ve nitido a cualquier tamano.
//
// No hay que tocar escenas ni scripts: cada Text se queda donde estaba (apagado) y le sale un hijo
// TextMeshPro que lo copia cada frame (texto, color, tamano, alineacion). Asi los scripts que cambian
// el .text (por ejemplo los porcentajes de volumen) siguen funcionando igual.
//
// Se aplica solo en el menu principal y en el menu de pausa (TextosNitidos.convertir).
// Si faltan los recursos de TextMeshPro (carpeta "Assets/TextMesh Pro"), no hace nada y se quedan los textos de antes.
public class TextosNitidos : MonoBehaviour
{
    private const string ESCENA_MENU = "MenuPrincipal";

    private static readonly Dictionary<Font, TMP_FontAsset> fuentes = new Dictionary<Font, TMP_FontAsset>();

    private Text origen;
    private TextMeshProUGUI copia;
    private string ultimoTexto;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void inicializarAutomatico()
    {
        SceneManager.sceneLoaded -= alCargarEscena;
        SceneManager.sceneLoaded += alCargarEscena;
        alCargarEscena(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void alCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name != ESCENA_MENU)
        {
            return;
        }

        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            convertir(raiz);
        }
    }

    // Convierte todos los Text que haya debajo de "raiz" (incluye los que estan apagados).
    public static void convertir(GameObject raiz)
    {
        if (!disponible())
        {
            return;
        }

        foreach (Text t in raiz.GetComponentsInChildren<Text>(true))
        {
            if (t.GetComponent<TextosNitidos>() == null)
            {
                t.gameObject.AddComponent<TextosNitidos>().preparar(t);
            }
        }
    }

    // El TextMeshPro que reemplaza a un Text (null si no se convirtio).
    public static TextMeshProUGUI copiaDe(Text t)
    {
        TextosNitidos n = t != null ? t.GetComponent<TextosNitidos>() : null;
        return n != null ? n.copia : null;
    }

    private static bool? hayShader;

    private static bool disponible()
    {
        if (hayShader == null)
        {
            hayShader = Shader.Find("TextMeshPro/Mobile/Distance Field") != null;
            if (hayShader == false)
            {
                Debug.LogWarning("[Goldy Pond] Faltan los recursos de TextMeshPro: los textos se quedan como estaban.");
            }
        }

        return hayShader.Value;
    }

    private static TMP_FontAsset fuenteTMP(Font f)
    {
        if (f == null)
        {
            return TMP_Settings.defaultFontAsset;
        }

        if (!fuentes.TryGetValue(f, out TMP_FontAsset fa) || fa == null)
        {
            // 90 pt de muestra y 9 px de margen: orillas limpias hasta en titulos grandes.
            fa = TMP_FontAsset.CreateFontAsset(f, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            if (fa == null)
            {
                fa = TMP_Settings.defaultFontAsset;
            }
            else
            {
                fa.name = f.name + " (nitida)";
            }

            fuentes[f] = fa;
        }

        return fa;
    }

    private void preparar(Text t)
    {
        origen = t;

        GameObject go = new GameObject("Texto nitido", typeof(RectTransform));
        go.layer = t.gameObject.layer;
        go.transform.SetParent(t.transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        copia = go.AddComponent<TextMeshProUGUI>();
        copia.font = fuenteTMP(t.font);
        copia.raycastTarget = false;
        copia.richText = t.supportRichText;
        copia.overflowMode = TextOverflowModes.Overflow;
        copia.textWrappingMode = t.horizontalOverflow == HorizontalWrapMode.Wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        copia.extraPadding = true;

        // La sombra del Text viejo se vuelve una sombra suave de TextMeshPro.
        Shadow sombra = t.GetComponent<Shadow>();
        if (sombra != null && copia.font != null)
        {
            Material m = copia.fontMaterial; // copia propia del material
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", sombra.effectColor);
            m.SetFloat("_UnderlayOffsetX", Mathf.Clamp(sombra.effectDistance.x * 0.25f, -1f, 1f));
            m.SetFloat("_UnderlayOffsetY", Mathf.Clamp(sombra.effectDistance.y * 0.25f, -1f, 1f));
            m.SetFloat("_UnderlaySoftness", 0.35f);
            sombra.enabled = false;
        }

        copiar(true);
        t.enabled = false;
    }

    private void LateUpdate()
    {
        copiar(false);
    }

    private void copiar(bool todo)
    {
        if (origen == null || copia == null)
        {
            return;
        }

        if (todo || ultimoTexto != origen.text)
        {
            ultimoTexto = origen.text;
            copia.text = origen.text;
        }

        if (copia.color != origen.color)
        {
            copia.color = origen.color;
        }

        if (todo || copia.fontSize != origen.fontSize)
        {
            copia.fontSize = origen.fontSize;
            copia.fontStyle = estilo(origen.fontStyle);
            copia.alignment = alineacion(origen.alignment);
            copia.lineSpacing = (origen.lineSpacing - 1f) * 100f;
        }
    }

    private static FontStyles estilo(FontStyle s)
    {
        switch (s)
        {
            case FontStyle.Bold: return FontStyles.Bold;
            case FontStyle.Italic: return FontStyles.Italic;
            case FontStyle.BoldAndItalic: return FontStyles.Bold | FontStyles.Italic;
            default: return FontStyles.Normal;
        }
    }

    private static TextAlignmentOptions alineacion(TextAnchor a)
    {
        switch (a)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.MidlineRight;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Midline;
        }
    }
}
