using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class VidaBosqueTropical : MonoBehaviour
{
    private const int Frecuencia = 24000;
    private const float GananciaBosque = 1.30f;
    private readonly List<AudioClip> clips = new();
    private readonly RaycastHit[] contactos = new RaycastHit[12];
    private readonly Salpicadura[] ondas = new Salpicadura[6];
    private AmbientacionBosqueTropical ambiente;
    private Transform terreno;
    private AudioSource agua;
    private AudioSource hojas;
    private AudioSource pisadas;
    private AudioClip tierra;
    private AudioClip ladrillo;
    private AudioClip chapoteo;
    private AudioClip acierto;
    private float proximaZona;
    private float proximoPaso;
    private Vector3 ultimoPaso;
    private int siguienteOnda;
    private bool enBosque;
    private Light sol;
    private LightShadows sombrasAnteriores;
    private float intensidadSombraAnterior;
    private AmbientMode modoAnterior;
    private Color cieloAnterior, horizonteAnterior, sueloAnterior;
    private Material aguaClara;

    private sealed class Salpicadura
    {
        public LineRenderer borde;
        public Transform[] gotas;
        public Vector3 origen;
        public float comienzo = -10f;
    }

    public void Configurar(Transform suelo, AmbientacionBosqueTropical ambientacion)
    {
        terreno = suelo;
        ambiente = ambientacion;
        agua = Fuente("Agua cercana", 12f, 50f, .45f);
        agua.clip = Generar("Murmullo de agua", 5f, (t, lento, rapido) =>
            (rapido * .23f + lento * .67f) * (.66f + .17f * Onda(1.6f, t) + .09f * Onda(2.8f, t)));
        hojas = Fuente("Hojas y aves", 12f, 50f, .4f);
        hojas.clip = Generar("Follaje y aves", 9f, (t, lento, rapido) =>
            (rapido * .07f + lento * .28f) * (.6f + .22f * Onda(.44f, t)) +
            Canto(t, 1.26f, 1210f) + Canto(t, 1.57f, 1470f) +
            Canto(t, 5.7f, 980f) + Canto(t, 5.95f, 1320f));
        agua.loop = hojas.loop = true;
        pisadas = Fuente("Pisadas y confirmaciones", 12f, 50f, .15f);
        tierra = Generar("Paso en tierra", .135f, (t, lento, rapido) =>
            Mathf.Exp(-t * 29f) * (lento * .72f + rapido * .18f + Onda(68f, t) * .12f));
        ladrillo = Generar("Paso en ladrillo", .09f, (t, lento, rapido) =>
            Mathf.Exp(-t * 54f) * (rapido * .5f + Onda(223f, t) * .19f + Onda(418f, t) * .09f));
        chapoteo = Generar("Paso en agua", .23f, (t, lento, rapido) =>
            Mathf.Exp(-t * 17f) * (rapido * .4f + lento * .28f) *
            (.72f + .24f * Onda(27f, t) + .15f * Onda(58f, t)));
        acierto = Generar("Reto completado", .6f, (t, _, __) =>
            Nota(t, 0f, 523f) + Nota(t, .13f, 659f) + Nota(t, .26f, 784f));
        PrepararOndas();
    }

    public void Actualizar(Rigidbody jugador, CapsuleCollider capsula)
    {
        if (!jugador || !capsula) return;
        Vector3 local = terreno.InverseTransformPoint(jugador.position);
        bool dentro = local.x >= 0 && local.x < 200 && local.z >= 0 && local.z < 200;
        if (dentro != enBosque)
            CambiarZona(dentro, jugador.position);
        if (!dentro) return;

        if (Time.time >= proximaZona)
        {
            proximaZona = Time.time + .24f;
            bool cerca = ambiente.BuscarAguaCercana(jugador.position, out Vector3 aguaCercana);
            if (cerca) agua.transform.position = aguaCercana;
            agua.volume = cerca ? .44f * GananciaBosque * (1f - Mathf.InverseLerp(1.5f, 12f, Vector3.Distance(jugador.position, aguaCercana))) : 0f;
            hojas.transform.position = ambiente.ArbolCercano(jugador.position);
            hojas.volume = .43f * GananciaBosque * (1f - Mathf.InverseLerp(2f, 17f, Vector3.Distance(jugador.position, hojas.transform.position)));
        }

        Vector3 avance = jugador.position - ultimoPaso;
        float distancia = new Vector2(avance.x, avance.z).magnitude;
        if (distancia > 3.5f)
            ultimoPaso = jugador.position;
        else if (Time.time >= proximoPaso && distancia > .72f)
            IntentarPisada(jugador, capsula);
        DibujarOndas();
    }

    public void Confirmar()
    {
        if (enBosque && pisadas) pisadas.PlayOneShot(acierto, .35f * GananciaBosque);
    }

    private void IntentarPisada(Rigidbody jugador, CapsuleCollider capsula)
    {
        Vector3 pie = capsula.bounds.center;
        pie.y = capsula.bounds.min.y;
        int cantidad = Physics.RaycastNonAlloc(pie + Vector3.up * .17f, Vector3.down, contactos, .36f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider apoyo = null;
        float menor = float.PositiveInfinity;
        for (int i = 0; i < cantidad; i++)
        {
            var impacto = contactos[i];
            if (impacto.collider.attachedRigidbody == jugador || impacto.normal.y < .55f ||
                impacto.distance >= menor) continue;
            menor = impacto.distance;
            apoyo = impacto.collider;
        }
        if (!apoyo) return;

        bool mojado = pie.y < ambiente.SuperficieAgua + .045f && ambiente.HayAgua(pie);
        bool sobreLadrillo = !apoyo.transform.IsChildOf(terreno) || ambiente.SobreSendero(pie);
        pisadas.transform.position = pie;
        pisadas.pitch = UnityEngine.Random.Range(.88f, 1.13f);
        pisadas.PlayOneShot(mojado ? chapoteo : sobreLadrillo ? ladrillo : tierra, (mojado ? .49f : .41f) * GananciaBosque);
        if (mojado)
        {
            var onda = ondas[siguienteOnda];
            siguienteOnda = (siguienteOnda + 1) % ondas.Length;
            pie.y = ambiente.SuperficieAgua + .027f;
            onda.origen = pie;
            onda.comienzo = Time.time;
        }
        ultimoPaso = jugador.position;
        proximoPaso = Time.time + .16f;
    }

    private void CambiarZona(bool activa, Vector3 posicion)
    {
        enBosque = activa;
        if (!activa)
        {
            agua.Stop();
            hojas.Stop();
            foreach (Salpicadura onda in ondas) Desactivar(onda);
            RenderSettings.ambientMode = modoAnterior;
            RenderSettings.ambientSkyColor = cieloAnterior;
            RenderSettings.ambientEquatorColor = horizonteAnterior;
            RenderSettings.ambientGroundColor = sueloAnterior;
            if (sol)
            {
                sol.shadows = sombrasAnteriores;
                sol.shadowStrength = intensidadSombraAnterior;
            }
            return;
        }

        ultimoPaso = posicion;
        proximaZona = 0f;
        agua.volume = hojas.volume = 0f;
        if (Application.isPlaying)
        {
            agua.Play();
            hojas.Play();
        }
        modoAnterior = RenderSettings.ambientMode;
        cieloAnterior = RenderSettings.ambientSkyColor;
        horizonteAnterior = RenderSettings.ambientEquatorColor;
        sueloAnterior = RenderSettings.ambientGroundColor;
        RenderSettings.ambientSkyColor = new Color(.67f, .76f, .75f);
        RenderSettings.ambientEquatorColor = new Color(.47f, .55f, .50f);
        RenderSettings.ambientGroundColor = new Color(.33f, .36f, .28f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        sol = RenderSettings.sun;
        if (!sol)
            foreach (Light luz in FindObjectsByType<Light>())
                if (luz.type == LightType.Directional && luz.isActiveAndEnabled) { sol = luz; break; }
        if (sol)
        {
            sombrasAnteriores = sol.shadows;
            intensidadSombraAnterior = sol.shadowStrength;
            if (sol.shadows != LightShadows.None)
            {
                sol.shadows = LightShadows.Soft;
                sol.shadowStrength = Mathf.Min(sol.shadowStrength, .61f);
            }
        }
    }

    private void PrepararOndas()
    {
        Shader shader = Resources.Load<Shader>("OndasBosque") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
        aguaClara = new Material(shader) { color = new Color32(144, 226, 221, 255) };
        if (aguaClara.HasProperty("_Ondas")) aguaClara.SetFloat("_Ondas", 0f);
        for (int i = 0; i < ondas.Length; i++)
        {
            var raiz = new GameObject("Onda de pisada", typeof(LineRenderer));
            raiz.transform.SetParent(transform, false);
            raiz.transform.rotation = Quaternion.Euler(90, 0, 0);
            var borde = raiz.GetComponent<LineRenderer>();
            borde.sharedMaterial = aguaClara;
            borde.positionCount = 20;
            borde.loop = true;
            borde.alignment = LineAlignment.TransformZ;
            borde.shadowCastingMode = ShadowCastingMode.Off;
            var onda = new Salpicadura { borde = borde, gotas = new Transform[4] };
            for (int j = 0; j < onda.gotas.Length; j++)
            {
                var gota = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gota.name = "Gota de pisada";
                gota.transform.SetParent(raiz.transform, false);
                gota.GetComponent<Collider>().enabled = false;
                var renderer = gota.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = aguaClara;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                onda.gotas[j] = gota.transform;
            }
            Desactivar(onda);
            ondas[i] = onda;
        }
    }

    private void DibujarOndas()
    {
        foreach (Salpicadura onda in ondas)
        {
            float edad = Time.time - onda.comienzo;
            if (edad >= .56f)
            {
                Desactivar(onda);
                continue;
            }
            onda.borde.gameObject.SetActive(true);
            float t = edad / .56f;
            onda.borde.widthMultiplier = .032f * (1f - t);
            for (int i = 0; i < onda.borde.positionCount; i++)
            {
                float ángulo = i * (2f * Mathf.PI / onda.borde.positionCount);
                onda.borde.SetPosition(i, onda.origen + new Vector3(Mathf.Cos(ángulo), 0, Mathf.Sin(ángulo)) * (.1f + .42f * t));
            }
            for (int i = 0; i < onda.gotas.Length; i++)
            {
                float ángulo = i * Mathf.PI / 2f + .45f;
                Vector3 rumbo = new(Mathf.Cos(ángulo), 0, Mathf.Sin(ángulo));
                onda.gotas[i].position = onda.origen + rumbo * (.08f + .46f * t) +
                    Vector3.up * (.34f * Mathf.Sin(t * Mathf.PI));
                onda.gotas[i].localScale = Vector3.one * (.09f * (1f - t));
            }
        }
    }

    private static void Desactivar(Salpicadura onda)
    {
        onda.borde.gameObject.SetActive(false);
        onda.comienzo = -10f;
    }

    private AudioSource Fuente(string nombre, float mínimo, float máximo, float espacio)
    {
        var objeto = new GameObject(nombre, typeof(AudioSource));
        objeto.transform.SetParent(transform, false);
        var fuente = objeto.GetComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.spatialBlend = espacio;
        fuente.dopplerLevel = 0f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.minDistance = mínimo;
        fuente.maxDistance = máximo;
        return fuente;
    }

    private AudioClip Generar(string nombre, float duracion, Func<float, float, float, float> onda)
    {
        var azar = new System.Random(nombre.Length * 617);
        var muestras = new float[Mathf.RoundToInt(Frecuencia * duracion)];
        float lento = 0f, medio = 0f;
        for (int i = 0; i < muestras.Length; i++)
        {
            float t = (float)i / Frecuencia;
            float ruido = (float)azar.NextDouble() * 2f - 1f;
            lento += (ruido - lento) * .022f;
            medio += (ruido - medio) * .22f;
            float borde = Mathf.Clamp01(Mathf.Min(t, duracion - t) * 190f);
            muestras[i] = onda(t, lento, medio - lento) * borde;
        }
        AudioClip clip = AudioClip.Create(nombre, muestras.Length, 1, Frecuencia, false);
        clip.SetData(muestras, 0);
        clips.Add(clip);
        return clip;
    }

    private static float Onda(float hz, float t) => Mathf.Sin(t * hz * Mathf.PI * 2f);

    private static float Nota(float t, float inicio, float hz)
    {
        float edad = t - inicio;
        return edad < 0 ? 0 : Onda(hz, edad) * Mathf.Clamp01(edad * 100f) * Mathf.Exp(-edad * 12f) * .24f;
    }

    private static float Canto(float t, float inicio, float hz)
    {
        float edad = t - inicio;
        return edad < 0 || edad >= .24f ? 0 :
            Mathf.Sin(2f * Mathf.PI * (hz * edad + 360f * edad * edad)) *
            Mathf.Sin(Mathf.PI * edad / .24f) * .095f;
    }

    private void OnDisable()
    {
        if (enBosque) CambiarZona(false, Vector3.zero);
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in clips) Destroy(clip);
        if (aguaClara) Destroy(aguaClara);
    }
}
