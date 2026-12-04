using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Lo que se tiene que acordar el juego al cambiar de escena (Aldea <-> Subterraneo), porque Unity
// vuelve a cargar cada escena desde cero:
// - lo que traes en la barra (y que casilla tenias seleccionada)
// - que objetos ya recogiste (para que no vuelvan a aparecer)
// - cuantos engranajes pusiste en cada mecanismo (y si la trampilla quedo abierta)
// - que puertas con llave ya abriste
// - en que punto tienes que aparecer al llegar (PuntoLlegada)
// Solo dura mientras el juego esta abierto (no es un "guardar partida").
public static class EstadoJuego
{
    private struct ObjetoBarra { public string objeto; public int cantidad; public Sprite icono; }

    private static readonly List<ObjetoBarra> barra = new List<ObjetoBarra>();
    private static int seleccionada;
    private static bool hayBarraGuardada;
    private static readonly HashSet<string> recogidos = new HashSet<string>();
    private static readonly Dictionary<string, int> mecanismos = new Dictionary<string, int>();
    private static readonly HashSet<string> puertasAbiertas = new HashSet<string>();
    private static readonly HashSet<string> palancas = new HashSet<string>();
    private static readonly HashSet<string> dialogosVistos = new HashSet<string>();
    public static bool yaVioDialogo(string id) => dialogosVistos.Contains(id);
    public static void marcarDialogoVisto(string id) => dialogosVistos.Add(id);

    // true despues de haber bajado al subterraneo (las palancas de la Aldea solo funcionan asi).
    public static bool VisitoSubterraneo { get; private set; }

    // Cuantas palancas de la Aldea estan activadas (se cuenta al salir de la Aldea).
    public static int PalancasActivadas => palancas.Count;

    // Id del PuntoLlegada donde debe aparecer el jugador en la siguiente escena. Vacio = donde esta en la escena.
    public static string Llegada { get; set; }

    // Empezar de cero (ej. te atrapo un villano): se olvida todo lo de la partida.
    public static void nuevaPartida()
    {
        reiniciar();
        Inventarios.reiniciar();
        MecanismoPines.reiniciar();
        LaberintoAutomatico.reiniciar();
        Caceria.reiniciar();
        VillanoLaberinto.reiniciar();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void reiniciar()
    {
        // Al darle Play de nuevo en el editor se empieza limpio.
        barra.Clear(); recogidos.Clear(); mecanismos.Clear(); puertasAbiertas.Clear(); palancas.Clear(); dialogosVistos.Clear();
        seleccionada = 0; hayBarraGuardada = false; Llegada = null; VisitoSubterraneo = false;
    }

    // Nombre unico de un objeto: escena + ruta en la jerarquia.
    public static string clave(GameObject go)
    {
        StringBuilder sb = new StringBuilder(go.name);
        for (Transform t = go.transform.parent; t != null; t = t.parent)
        {
            sb.Insert(0, t.name + "/");
        }

        return go.scene.name + ":" + sb;
    }

    public static void marcarRecogido(GameObject go)
    {
        recogidos.Add(clave(go));
    }

    // Guarda todo antes de salir de la escena actual.
    public static void guardarEstado()
    {
        BarraHerramientas b = BarraHerramientas.Instancia;
        if (b != null)
        {
            barra.Clear();
            foreach (BarraHerramientas.Casilla c in b.casillas)
            {
                barra.Add(c == null || c.Libre
                    ? new ObjetoBarra()
                    : new ObjetoBarra { objeto = c.objeto, cantidad = c.cantidad, icono = c.icono != null ? c.icono.sprite : null });
            }

            seleccionada = b.seleccionada;
            hayBarraGuardada = true;
        }

        foreach (Mecanismo m in Object.FindObjectsByType<Mecanismo>(FindObjectsInactive.Include))
        {
            mecanismos[clave(m.gameObject)] = m.Puestas;
        }

        foreach (Puerta p in Object.FindObjectsByType<Puerta>(FindObjectsInactive.Include))
        {
            if (p.ConCerradura && !p.ConSeguro)
            {
                puertasAbiertas.Add(clave(p.gameObject));
            }
        }

        foreach (Palanca p in Object.FindObjectsByType<Palanca>(FindObjectsInactive.Include))
        {
            if (p.Activada)
            {
                palancas.Add(clave(p.gameObject));
            }
        }

        // Los objetos que traes se ven en la mano y se ponen en el mecanismo copiando el modelo de la escena:
        // hay que conservar ese modelo aunque la escena se borre.
        ObjetoEnMano.conservarModelos();
    }

    // Lo llama RecogiblesAutomaticos al cargar una escena, despues de preparar los recogibles.
    public static void restaurar(Scene escena)
    {
        if (escena.name == "Subterraneo")
        {
            VisitoSubterraneo = true;
        }

        foreach (Palanca p in Object.FindObjectsByType<Palanca>(FindObjectsInactive.Include))
        {
            if (p.gameObject.scene == escena && palancas.Contains(clave(p.gameObject)))
            {
                p.activarPalanca(false);
            }
        }

        // Objetos ya recogidos: se esconden, pero se guardan como modelo para la mano.
        foreach (ObjetoRecogible r in Object.FindObjectsByType<ObjetoRecogible>(FindObjectsInactive.Include))
        {
            if (r.gameObject.scene != escena || !recogidos.Contains(clave(r.gameObject)))
            {
                continue;
            }

            ObjetoEnMano.registrar(r.nombre, r.gameObject);
            r.gameObject.SetActive(false);
        }

        foreach (Mecanismo m in Object.FindObjectsByType<Mecanismo>(FindObjectsInactive.Include))
        {
            if (m.gameObject.scene == escena && mecanismos.TryGetValue(clave(m.gameObject), out int n))
            {
                m.restaurar(n);
            }
        }

        foreach (Puerta p in Object.FindObjectsByType<Puerta>(FindObjectsInactive.Include))
        {
            if (p.gameObject.scene == escena && puertasAbiertas.Contains(clave(p.gameObject)))
            {
                p.quitarSeguro();
            }
        }

        BarraHerramientas b = BarraHerramientas.Instancia;
        if (hayBarraGuardada && b != null && b.gameObject.scene == escena)
        {
            // Cada cosa en la misma casilla donde estaba.
            for (int i = 0; i < barra.Count && i < b.casillas.Length; i++)
            {
                b.poner(i, barra[i].objeto, barra[i].icono, barra[i].cantidad);
            }

            b.seleccionar(Mathf.Clamp(seleccionada, 0, b.casillas.Length - 1));
        }
    }
}
