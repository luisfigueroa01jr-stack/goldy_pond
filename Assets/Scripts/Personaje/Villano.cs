using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

// Un villano de la caceria (Boss, Villana1, Villana2, Villana3). Lo agrega solo la Caceria al darle Play:
// no hay que ponerlo a mano.
// - Esperando: quieto detras de la reja hasta que empieza la caceria.
// - Persiguiendo: camina (lento) hacia el jugador.
// - Deambulando: el jugador esta a salvo (en una casa, el molino o el laberinto): camina por Goldy Pond.
// Camina con NavMeshAgent sobre el NavMesh que arma la Caceria, que no deja pasar a las casas ni al molino.
// Si llega junto al jugador, lo atrapa (la Caceria hace el final).
public class Villano : MonoBehaviour
{
    public enum Estado { Esperando, Persiguiendo, Deambulando, Regresando, Patrullando, Quieto }

    // Como persigue (para que no vayan todos en fila y te acorralen):
    // Empuja = directo detras de ti. Rodea = se abre por un costado. Corta = se adelanta a donde huyes.
    // Intercepta = va a donde vas a estar en unos segundos.
    public enum Rol { Empuja, Rodea, Corta, Intercepta }
    [Header("Persecucion")]
    public Rol rol = Rol.Empuja;
    [Tooltip("Para 'Rodea': 1 = por la derecha, -1 = por la izquierda.")]
    public int lado = 1;

    [Tooltip("Velocidad persiguiendo (el jugador camina a 3 y corre a 6: corriendo te escapas facil).")]
    public float velocidadPersiguiendo = 3.75f;
    [Tooltip("Velocidad paseando por la aldea cuando el jugador está escondido.")]
    public float velocidadDeambulando = 1.5f;

    [Header("Arrastrarse")]
    [Tooltip("Segundos de cada jalon (avanza rapido, frena, y otra vez).")]
    public float duracionJalon = 0.85f;
    [Tooltip("Que tanto se inclina hacia adelante al arrastrarse (grados).")]
    public float inclinacion = 14f;
    [Tooltip("A qué distancia (metros, en horizontal) atrapa al jugador.")]
    public float distanciaAtrapar = 1.1f;

    [Tooltip("Grados que levanta la cabeza (el jefe viendo subir el elevador).")]
    public float mirarArriba;

    [Header("Efecto de cercania (Aldea)")]
    [Tooltip("Distancia a la que empieza a verse el borde gris y el temblor sutil.")]
    public float distanciaEfectoAldea = 16f;
    [Tooltip("Opacidad maxima del borde gris ligero.")]
    [Range(0f, 1f)] public float grisMaximo = 0.35f;
    [Tooltip("Apagado: ya no se tiñen las orillas de la pantalla cuando un villano se acerca (el temblor sigue).")]
    public bool mostrarOrillasAldea = false;
    [Tooltip("Intensidad maxima del temblor (metros que se mueve la camara cuando el villano esta pegado a ti). Crece poco a poco desde distanciaEfectoAldea.")]
    public float fuerzaTemblorAldea = 0.06f;

    [Header("Desvanecimiento al retirarse")]
    [Tooltip("Segundos que tarda el villano en volverse completamente transparente.")]
    public float duracionDesvanecimiento = 7f;

    private Material[] materialesInstancia;
    private Color[] coloresOriginales;
    private ParticleSystem psLuciernagas;
    private float tiempoDesvaneciendo;
    private bool desvaneciendo;
    private static Texture2D texLuciernaga;

    // Si esta puesto y regresa false, aunque te alcance no te atrapa (ej. dentro del molino, ya en el elevador).
    public System.Func<bool> puedeAtrapar;

    public Estado EstadoActual { get; private set; } = Estado.Esperando;
    public float Altura { get; private set; } = 1.9f;

    private NavMeshAgent agente;
    private Transform modelo;          // lo que se balancea al caminar
    private Vector3 posModelo;
    private Quaternion rotModelo;
    private float siguienteRuta;
    private float fase;

    private Vector3 posComprobacionAtasco;
    private float tiempoSinAvanzar;
    private float esquivandoHasta;
    private Vector3 puntoEsquive;
    private int ladoEsquivePreferido = 1;

    // La Caceria lo prepara cuando ya existe el NavMesh.
    public void preparar(float altura, Vector3 centroAldea, float radioAldea)
    {
        Altura = altura;
        this.centroAldea = centroAldea;
        this.radioAldea = radioAldea;
        fase = Random.value * 10f;

        modelo = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (modelo != null)
        {
            posModelo = modelo.localPosition;
            rotModelo = modelo.localRotation;
        }

        // Pegarlo al NavMesh (si quedo un poco arriba o abajo del suelo).
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 6f, NavMesh.AllAreas))
        {
            transform.position = hit.position;
        }

        agente = GetComponent<NavMeshAgent>();
        if (agente == null)
        {
            agente = gameObject.AddComponent<NavMeshAgent>();
        }

        agente.radius = 0.35f;
        agente.height = altura;
        agente.baseOffset = 0f;
        agente.speed = velocidadPersiguiendo;
        agente.angularSpeed = 240f;
        agente.acceleration = 14f;
        agente.updateRotation = false; // se voltea suave en Girar()
        agente.stoppingDistance = 0.5f;
        agente.autoBraking = true;
        agente.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agente.avoidancePriority = 40 + Random.Range(0, 20);
        agente.isStopped = true;
        lugar = transform.position;
        rotLugar = transform.rotation;

        if (GetComponent<VillanoLaberinto>() == null)
        {
            prepararEfectoAldea();
            prepararDesvanecimientoYLuciernagas();

        }
    }

    private Vector3 lugar;          // donde espera detras de la reja
    private Quaternion rotLugar;

    // Ya llego a su lugar detras de la reja (al retirarse).
    public bool EnSuLugar => agente == null || !agente.isOnNavMesh
        || Vector3.ProjectOnPlane(transform.position - lugar, Vector3.up).magnitude < 0.6f;

    // Lo pone en su lugar detras de la reja, quieto y mirando a la aldea.
    public void volverASuLugar()
    {
        if (agente != null && agente.isOnNavMesh)
        {
            agente.Warp(lugar);
        }
        else
        {
            transform.position = lugar;
        }

        transform.rotation = rotLugar;
        cambiar(Estado.Esperando);
        restaurarOpacidadYLuciernagas();

        if (modelo != null)
        {
            modelo.localPosition = posModelo;
            modelo.localRotation = rotModelo;
        }
    }

    private Vector3 centroAldea;
    private float radioAldea;

    public NavMeshAgent Agente => agente;

    // Donde se pasea cuando estas escondida (el jefe ronda cerca de donde te metiste).
    public void centrarPaseo(Vector3 centro, float radio)
    {
        centroAldea = centro;
        radioAldea = radio;
        siguienteRuta = 0f;
        if (EstadoActual == Estado.Deambulando && agente != null && agente.isOnNavMesh)
        {
            agente.ResetPath();
        }
    }

    // Patrulla (la villana del laberinto): camina hacia "destino" a velocidadPersiguiendo.
    public void irA(Vector3 destino)
    {
        cambiar(Estado.Patrullando);
        if (agente != null && agente.isOnNavMesh)
        {
            agente.isStopped = false;
            agente.SetDestination(destino);
        }
    }

    public void cambiar(Estado nuevo)
    {
        if (agente == null || !agente.isOnNavMesh || EstadoActual == nuevo)
        {
            EstadoActual = nuevo;
            return;
        }

        EstadoActual = nuevo;
        siguienteRuta = 0f;
        tiempoSinAvanzar = 0f;
        esquivandoHasta = 0f;
        posComprobacionAtasco = transform.position;

        switch (nuevo)
        {
            case Estado.Persiguiendo:
                agente.isStopped = false;
                break;
            case Estado.Deambulando:
                agente.isStopped = false;
                agente.ResetPath();
                break;
            case Estado.Regresando:
                agente.isStopped = false;
                agente.SetDestination(lugar);
                iniciarDesvanecimiento();
                break;
            default:
                agente.isStopped = true;
                agente.ResetPath();
                break;
        }
    }

    private void Update()
    {
        if (agente == null || !agente.isOnNavMesh)
        {
            return;
        }

        JugadorPrimeraPersona jugador = JugadorPrimeraPersona.Instancia;

        verificarAtasco();

        if (Time.time < esquivandoHasta)
        {
            // Mientras rodea el obstaculo, mantiene rumbo al punto alterno
            if (!agente.hasPath || agente.remainingDistance < 0.7f)
            {
                esquivandoHasta = 0f;
            }
        }
        else if (EstadoActual == Estado.Persiguiendo && jugador != null)
        {
            if (Time.time >= siguienteRuta)
            {
                siguienteRuta = Time.time + Random.Range(0.25f, 0.45f);
                Caceria c = Caceria.Instancia;
                Vector3 destino = c != null ? c.objetivoPara(this) : jugador.transform.position;
                if (c == null && NavMesh.SamplePosition(destino, out NavMeshHit cerca, 3f, NavMesh.AllAreas))
                {
                    destino = cerca.position;
                }

                agente.SetDestination(destino);
            }

            Vector3 diferencia = jugador.transform.position - transform.position;
            if (new Vector2(diferencia.x, diferencia.z).magnitude < distanciaAtrapar && Mathf.Abs(diferencia.y) < 2.5f
                && (puedeAtrapar == null || puedeAtrapar()))
            {
                if (Caceria.Instancia != null)
                {
                    Caceria.Instancia.atrapar(this);
                }
                else
                {
                    Caceria.atraparFuera(this); // en el subterraneo no hay Caceria
                }
            }
        }
        else if (EstadoActual == Estado.Deambulando)
        {
            if (Time.time >= siguienteRuta && (!agente.hasPath || agente.remainingDistance < 1f))
            {
                siguienteRuta = Time.time + Random.Range(1.5f, 4f); // se queda un ratito y luego a otro lado
                Vector3 punto = centroAldea + Random.insideUnitSphere * radioAldea;
                if (NavMesh.SamplePosition(punto, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    agente.SetDestination(hit.position);
                }
            }
        }

        if (desvaneciendo)
        {
            actualizarDesvanecimiento();
        }

        moverArrastrandose();
        girar();
        postura();

        if (GetComponent<VillanoLaberinto>() == null && jugador != null)
        {
            registrarCercaniaAldea(jugador.transform.position);
        }
    }

    private void verificarAtasco()
    {
        bool debeMoverse = (EstadoActual == Estado.Persiguiendo || EstadoActual == Estado.Deambulando || EstadoActual == Estado.Patrullando)
                           && !agente.isStopped;

        if (!debeMoverse)
        {
            tiempoSinAvanzar = 0f;
            posComprobacionAtasco = transform.position;
            return;
        }

        // Si ya esta encima del jugador (a distancia de ataque), no cuenta como atasco
        if (EstadoActual == Estado.Persiguiendo && JugadorPrimeraPersona.Instancia != null)
        {
            float distJugador = Vector3.ProjectOnPlane(JugadorPrimeraPersona.Instancia.transform.position - transform.position, Vector3.up).magnitude;
            if (distJugador <= distanciaAtrapar + 0.3f)
            {
                tiempoSinAvanzar = 0f;
                posComprobacionAtasco = transform.position;
                return;
            }
        }

        float desplazado = Vector3.ProjectOnPlane(transform.position - posComprobacionAtasco, Vector3.up).magnitude;
        if (desplazado > 0.45f)
        {
            // Se esta moviendo bien: actualiza punto de referencia
            posComprobacionAtasco = transform.position;
            tiempoSinAvanzar = 0f;
            return;
        }

        tiempoSinAvanzar += Time.deltaTime;
        if (tiempoSinAvanzar >= 1.25f)
        {
            tiempoSinAvanzar = 0f;
            posComprobacionAtasco = transform.position;
            elegirDireccionAlterna();
        }
    }

    private void elegirDireccionAlterna()
    {
        // Prueba angulos laterales y hacia atras para rodear paredes, esquinas o muebles
        float[] angulos = { 70f * ladoEsquivePreferido, -70f * ladoEsquivePreferido, 115f * ladoEsquivePreferido, -115f * ladoEsquivePreferido, 165f };
        Vector3 frente = transform.forward;
        Vector3 origenRayo = transform.position + Vector3.up * 0.6f;

        for (int i = 0; i < angulos.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, angulos[i], 0f) * frente;
            float distanciaPrueba = 3.5f;

            // Si hay una pared pegada en esa direccion, descarta ese angulo
            if (Physics.Raycast(origenRayo, dir, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                continue;
            }

            Vector3 candidato = transform.position + dir * distanciaPrueba;
            if (NavMesh.SamplePosition(candidato, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                // Verifica que exista un camino valido hasta ese punto alterno
                NavMeshPath ruta = new NavMeshPath();
                if (agente.CalculatePath(hit.position, ruta) && ruta.status == NavMeshPathStatus.PathComplete)
                {
                    puntoEsquive = hit.position;
                    esquivandoHasta = Time.time + 1.5f;
                    agente.ResetPath();
                    agente.SetDestination(puntoEsquive);
                    ladoEsquivePreferido = -ladoEsquivePreferido; // alterna lado en caso de volver a topar
                    return;
                }
            }
        }

        // Respaldo: elige cualquier punto cercano valido en el NavMesh
        Vector3 aleatorio = transform.position + Random.insideUnitSphere * 4f;
        if (NavMesh.SamplePosition(aleatorio, out NavMeshHit hitRespaldo, 4f, NavMesh.AllAreas))
        {
            puntoEsquive = hitRespaldo.position;
            esquivandoHasta = Time.time + 1.3f;
            agente.ResetPath();
            agente.SetDestination(puntoEsquive);
        }
    }

    private float jalon;          // 0..1 dentro de cada jalon
    private float empuje;         // que tan fuerte esta jalando ahora (0 = deslizandose, 1 = jalon)
    private float inclinacionActual, ladeoActual;
    private float yawAnterior;

    // No caminan: se arrastran a jalones. Cada jalon empieza rapido (se impulsan) y se va frenando
    // (se deslizan), como si se jalaran del suelo. La velocidad promedio queda cerca de la velocidad elegida.
    private void moverArrastrandose()
    {
        bool persigue = EstadoActual == Estado.Persiguiendo || EstadoActual == Estado.Patrullando;
        float baseVel = persigue ? velocidadPersiguiendo
                      : EstadoActual == Estado.Regresando ? velocidadDeambulando * 1.4f
                      : velocidadDeambulando;
        float duracion = persigue ? duracionJalon : duracionJalon * 1.5f;
        jalon += Time.deltaTime / duracion;
        if (jalon >= 1f)
        {
            jalon -= 1f;
        }

        // Impulso fuerte al inicio del jalon y luego se apaga.
        empuje = Mathf.Pow(1f - jalon, 2.2f);
        agente.speed = baseVel * Mathf.Lerp(0.55f, 1.6f, empuje);
    }

    // Se voltea suave hacia donde va (no de golpe).
    private void girar()
    {
        Vector3 v = Vector3.ProjectOnPlane(agente.velocity, Vector3.up);
        if (v.sqrMagnitude < 0.04f)
        {
            return;
        }

        Quaternion objetivo = Quaternion.LookRotation(v, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, objetivo, 1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    // Cuerpo agachado hacia adelante (mas en cada jalon), ladeado hacia dentro de las curvas
    // y meciendose despacio. Sin saltitos.
    private void postura()
    {
        if (modelo == null)
        {
            return;
        }

        float rapidez = Mathf.Clamp01(agente.velocity.magnitude / Mathf.Max(0.1f, velocidadPersiguiendo));
        float yaw = transform.eulerAngles.y;
        float giro = Mathf.DeltaAngle(yawAnterior, yaw) / Mathf.Max(Time.deltaTime, 0.0001f); // grados/s
        yawAnterior = yaw;

        float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
        inclinacionActual = Mathf.Lerp(inclinacionActual, rapidez * (inclinacion * 0.6f + inclinacion * 0.6f * empuje), k);
        ladeoActual = Mathf.Lerp(ladeoActual, Mathf.Clamp(-giro * 0.06f, -12f, 12f) * rapidez, k);

        fase += Time.deltaTime;
        float mecer = Mathf.Sin(fase * 1.7f) * 2.5f;                 // va y viene despacio
        float respirar = Mathf.Sin(fase * 1.1f) * 0.012f * Altura;    // sube y baja muy poquito
        float hundir = -0.03f * Altura * empuje * rapidez;            // se pega al suelo al jalar

        modelo.localPosition = posModelo + Vector3.up * (respirar + hundir);
        // inclinarse hacia adelante (+X), ladearse (Z) y mecerse (Y), sobre la rotacion original del modelo
        modelo.localRotation = Quaternion.Euler(inclinacionActual - mirarArriba, mecer, ladeoActual + mecer * 0.4f) * rotModelo;
    }

    // Voltea a ver al jugador (cuando lo atrapa).
    public void mirarHacia(Vector3 punto)
    {
        Vector3 d = Vector3.ProjectOnPlane(punto - transform.position, Vector3.up);
        if (d.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        if (modelo != null)
        {
            modelo.localPosition = posModelo;
            modelo.localRotation = rotModelo;
        }
    }

    private static Image bordeGris;
    private static float alfaGris;
    private static float distanciaMasCercanaAldea = float.MaxValue;
    private static int ultimoFrameMedido = -1;
    private static Vector3 offsetTemblorAldea;
    private static float refDistEfecto = 16f;
    private static float refGrisMax = 0.35f;
    private static float refFuerzaTemblor = 0.06f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void limpiarEfectoAldea()
    {
        bordeGris = null;
        alfaGris = 0f;
        distanciaMasCercanaAldea = float.MaxValue;
        ultimoFrameMedido = -1;
        offsetTemblorAldea = Vector3.zero;
    }

    private void prepararEfectoAldea()
    {
        refDistEfecto = distanciaEfectoAldea;
        refGrisMax = mostrarOrillasAldea ? grisMaximo : 0f;
        refFuerzaTemblor = fuerzaTemblorAldea;

        if (bordeGris != null)
        {
            return;
        }

        GameObject go = new GameObject("Orillas grises (aldea)", typeof(Canvas));
        DontDestroyOnLoad(go);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 640;

        GameObject img = new GameObject("Gris", typeof(RectTransform), typeof(Image));
        img.transform.SetParent(go.transform, false);
        RectTransform rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        bordeGris = img.GetComponent<Image>();
        bordeGris.raycastTarget = false;
        bordeGris.sprite = Caceria.spriteOrillasRojas();
        bordeGris.color = new Color(0.65f, 0.67f, 0.7f, 0f);
        bordeGris.enabled = false;
    }

    private void registrarCercaniaAldea(Vector3 posJugador)
    {
        if (ultimoFrameMedido != Time.frameCount)
        {
            ultimoFrameMedido = Time.frameCount;
            distanciaMasCercanaAldea = float.MaxValue;
        }

        // Solo cuenta si el villano esta activo persiguiendo o deambulando cerca
        if (EstadoActual == Estado.Persiguiendo || EstadoActual == Estado.Deambulando)
        {
            float d = Vector3.Distance(transform.position, posJugador);
            if (d < distanciaMasCercanaAldea)
            {
                distanciaMasCercanaAldea = d;
            }
        }
    }

    private void LateUpdate()
    {
        // Solo lo ejecuta un villano de la aldea por frame
        if (GetComponent<VillanoLaberinto>() != null || ultimoFrameMedido != Time.frameCount)
        {
            return;
        }
        ultimoFrameMedido = -1;

        float cerca = 1f - Mathf.InverseLerp(1.5f, refDistEfecto, distanciaMasCercanaAldea);
        Cercania.reportar(cerca, distanciaMasCercanaAldea); // pantalla sin color y faroles que titilan (EfectosCercania)
        float objetivoAlfa = cerca <= 0.001f ? 0f : refGrisMax * (cerca * cerca);

        alfaGris = Mathf.Lerp(alfaGris, objetivoAlfa, 1f - Mathf.Exp(-4f * Time.deltaTime));
        if (bordeGris != null)
        {
            bordeGris.enabled = alfaGris > 0.004f;
            bordeGris.color = new Color(0.65f, 0.67f, 0.7f, alfaGris);
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }

        cam.transform.localPosition -= offsetTemblorAldea;
        offsetTemblorAldea = Vector3.zero;

        if (cerca > 0.05f)
        {
            float amplitud = refFuerzaTemblor * (cerca * cerca);
            offsetTemblorAldea = new Vector3(
                (Mathf.PerlinNoise(Time.time * 22f, 1.5f) - 0.5f) * 2f * amplitud,
                (Mathf.PerlinNoise(1.5f, Time.time * 22f) - 0.5f) * 2f * amplitud,
                0f
            );
            cam.transform.localPosition += offsetTemblorAldea;
        }
    }

    private void prepararDesvanecimientoYLuciernagas()
    {
        var listaMats = new System.Collections.Generic.List<Material>();
        var listaCols = new System.Collections.Generic.List<Color>();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            Material[] mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                listaMats.Add(mats[i]);
                Color c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor")
                        : (mats[i].HasProperty("_Color") ? mats[i].color : Color.white);
                c.a = 1f;
                listaCols.Add(c);
            }
        }

        materialesInstancia = listaMats.ToArray();
        coloresOriginales = listaCols.ToArray();

        // Crea el sistema de particulas de luciernagas rojas identico en brillo y suavidad a LuciernagasAmbiente
        GameObject goPs = new GameObject("LuciernagasRojas");
        goPs.transform.SetParent(transform, false);
        goPs.transform.localPosition = new Vector3(0f, Altura * 0.5f, 0f);

        psLuciernagas = goPs.AddComponent<ParticleSystem>();
        Color rojoLuciernaga = new Color(1f, 0.16f, 0.10f, 1f);

        var main = psLuciernagas.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        main.startColor = rojoLuciernaga;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        var emission = psLuciernagas.emission;
        emission.rateOverTime = 24f;

        var shape = psLuciernagas.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.9f, Altura * 0.9f, 0.9f);

        // Conserva el vuelo organico alrededor del villano
        var noise = psLuciernagas.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 1.4f;
        noise.scrollSpeed = 0.6f;

        // Curva de brillo y tamano igual a LuciernagasAmbiente
        var colLife = psLuciernagas.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(rojoLuciernaga * 0.6f, 0f),
                new GradientColorKey(rojoLuciernaga * 1.4f, 0.5f),
                new GradientColorKey(rojoLuciernaga * 0.5f, 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.35f),
                new GradientAlphaKey(1f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var sizeLife = psLuciernagas.sizeOverLifetime;
        sizeLife.enabled = true;
        AnimationCurve curvaTam = new AnimationCurve();
        curvaTam.AddKey(0f, 0.2f);
        curvaTam.AddKey(0.45f, 1.15f);
        curvaTam.AddKey(1f, 0.1f);
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, curvaTam);

        var psr = goPs.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material matPs = new Material(sh);
        Texture2D tex = obtenerTexturaLuciernaga();
        matPs.SetTexture("_BaseMap", tex);
        matPs.mainTexture = tex;
        matPs.SetFloat("_Surface", 1f);
        matPs.SetFloat("_Blend", 2f); // Additive (suma brillo HDR)
        matPs.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        matPs.EnableKeyword("_BLENDMODE_ADD");
        matPs.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        matPs.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        matPs.SetInt("_ZWrite", 0);
        if (matPs.HasProperty("_BaseColor")) matPs.SetColor("_BaseColor", rojoLuciernaga * 2.6f);
        psr.material = matPs;

        psLuciernagas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private static Texture2D obtenerTexturaLuciernaga()
    {
        if (texLuciernaga != null) return texLuciernaga;
        int tam = 64;
        texLuciernaga = new Texture2D(tam, tam, TextureFormat.RGBA32, false);
        float c = (tam - 1) * 0.5f;
        for (int y = 0; y < tam; y++)
        {
            for (int x = 0; x < tam; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                float brillo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                texLuciernaga.SetPixel(x, y, new Color(1f, 1f, 1f, brillo));
            }
        }
        texLuciernaga.Apply();
        return texLuciernaga;
    }

    private void iniciarDesvanecimiento()
    {
        if (GetComponent<VillanoLaberinto>() != null) return;
        desvaneciendo = true;
        tiempoDesvaneciendo = 0f;
        aplicarModoTransparente(true);

        if (psLuciernagas != null)
        {
            psLuciernagas.Clear();
            psLuciernagas.Play();
        }
    }

    private void actualizarDesvanecimiento()
    {
        tiempoDesvaneciendo += Time.deltaTime;
        float t = Mathf.Clamp01(tiempoDesvaneciendo / Mathf.Max(0.1f, duracionDesvanecimiento));
        // Curva suave para que los ultimos porcentajes se desvanezcan sin corte brusco
        float alfa = Mathf.Pow(1f - t, 1.8f);

        if (materialesInstancia != null)
        {
            for (int i = 0; i < materialesInstancia.Length; i++)
            {
                Material m = materialesInstancia[i];
                if (m == null) continue;
                Color c = coloresOriginales[i];
                c.a = alfa;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                else if (m.HasProperty("_Color")) m.color = c;
            }
        }

        // Deja de emitir luciernagas 2 segundos antes del final para que las que quedan se apaguen solas
        if (t >= 0.72f && psLuciernagas != null && psLuciernagas.isEmitting)
        {
            psLuciernagas.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (t >= 1f)
        {
            volverASuLugar();
        }
    } 

    private void restaurarOpacidadYLuciernagas()
    {
        desvaneciendo = false;
        tiempoDesvaneciendo = 0f;

        if (psLuciernagas != null)
        {
            psLuciernagas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        if (materialesInstancia != null)
        {
            aplicarModoTransparente(false);
            for (int i = 0; i < materialesInstancia.Length; i++)
            {
                Material m = materialesInstancia[i];
                if (m == null) continue;
                Color c = coloresOriginales[i];
                c.a = 1f;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                else if (m.HasProperty("_Color")) m.color = c;
            }
        }
    }

    private void aplicarModoTransparente(bool transparente)
    {
        if (materialesInstancia == null) return;

        for (int i = 0; i < materialesInstancia.Length; i++)
        {
            Material m = materialesInstancia[i];
            if (m == null) continue;

            // Evita tintes azules por reflejos especulares/ambientales al cambiar modo en URP Lit
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", transparente ? 0f : 1f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", transparente ? 0f : 1f);

            if (transparente)
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
                m.SetOverrideTag("RenderType", "Opaque");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                m.SetInt("_ZWrite", 1);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }
        }
    }
}
