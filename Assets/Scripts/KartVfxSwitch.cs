using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Turns a Visual Effect on and off (or drives its exposed properties) from what the kart is doing.
/// Put it on a GameObject with a Visual Effect, anywhere under the kart's KartModel.
/// It finds the KartMotor itself; outside a kart it does nothing.
///
/// Two modes:
///  - Whole Effect: plays the effect while the condition is true and stops it otherwise.
///    Needs nothing in the graph. Particles still alive finish their lifetime.
///  - Properties: the effect keeps playing; each row sets one exposed Bool or Float in the graph.
///    Wire an exposed Bool to a spawn context's or block's Activation port to switch spawning on/off.
///
/// A condition is true when the kart has ANY of the "When Any Of" states
/// and ALL of the "Only If All Of" states. Leave "When Any Of" empty and the condition is never true.
/// See Assets/VFX/Kart/README.md.
/// </summary>
[RequireComponent(typeof(VisualEffect))]
[AddComponentMenu("Kart/Kart Vfx Switch")]
public class KartVfxSwitch : MonoBehaviour
{
    public enum SwitchMode { WholeEffect, Properties }

    public enum FloatSource
    {
        SpeedFraction, // 0 standing still, 1 at top speed (no higher, also while boosting)
        Speed,         // forward speed in m/s, always positive
        Steer,         // steering input, -1 full left to +1 full right
        SideSlip,      // sideways speed in m/s, always positive
    }

    [Serializable]
    public class Condition
    {
        [Tooltip("True when the kart has any of these states. Pick 'Everything' for always.")]
        public KartState whenAnyOf;
        [Tooltip("...and also has all of these states (e.g. Grounded). Leave empty for no extra requirement.")]
        public KartState onlyIfAllOf;

        public bool IsMet(KartState state) =>
            (state & whenAnyOf) != 0 && (state & onlyIfAllOf) == onlyIfAllOf;
    }

    [Serializable]
    public class BoolProperty
    {
        [VfxPropertyName(typeof(bool))]
        [Tooltip("An exposed Bool in the graph's Blackboard.")]
        public string property;
        public Condition condition = new Condition();
    }

    [Serializable]
    public class FloatProperty
    {
        [VfxPropertyName(typeof(float))]
        [Tooltip("An exposed Float in the graph's Blackboard.")]
        public string property;
        public FloatSource source = FloatSource.SpeedFraction;
        [Tooltip("Source values mapped to the output range; values outside are clamped.\nSpeedFraction: 0..1, Speed: 0..top speed (m/s), Steer: -1..1, SideSlip: 0..a few m/s.")]
        public Vector2 sourceRange = new Vector2(0f, 1f);
        [Tooltip("Value sent to the graph at the start and the end of the source range.")]
        public Vector2 outputRange = new Vector2(0f, 1f);
    }

    [SerializeField] SwitchMode mode = SwitchMode.WholeEffect;

    [Tooltip("Whole Effect mode: the effect plays while this is true.")]
    [SerializeField] Condition playWhen = new Condition { whenAnyOf = KartState.Moving };

    [SerializeField] List<BoolProperty> bools = new List<BoolProperty>();
    [SerializeField] List<FloatProperty> floats = new List<FloatProperty>();

    VisualEffect effect;
    KartMotor motor;
    KartInputSource input;

    bool? playing;
    int[] boolIds;
    bool?[] lastBools;
    int[] floatIds;
    float?[] lastFloats;

    void Awake()
    {
        effect = GetComponent<VisualEffect>();
        motor = GetComponentInParent<KartMotor>();
        if (motor != null) input = motor.GetComponent<KartInputSource>();

        boolIds = new int[bools.Count];
        lastBools = new bool?[bools.Count];
        for (int i = 0; i < bools.Count; i++)
            boolIds[i] = ResolveId(bools[i].property, typeof(bool));

        floatIds = new int[floats.Count];
        lastFloats = new float?[floats.Count];
        for (int i = 0; i < floats.Count; i++)
            floatIds[i] = ResolveId(floats[i].property, typeof(float));
    }

    void OnEnable()
    {
        // The effect restarts itself when re-enabled, so push every value again.
        playing = null;
        if (lastBools != null) Array.Clear(lastBools, 0, lastBools.Length);
        if (lastFloats != null) Array.Clear(lastFloats, 0, lastFloats.Length);
    }

    // -1 when the property can't be set, so a typo or a renamed property warns once instead of every frame.
    int ResolveId(string propertyName, Type type)
    {
        if (string.IsNullOrEmpty(propertyName)) return -1;
        int id = Shader.PropertyToID(propertyName);
        bool exists = type == typeof(bool) ? effect.HasBool(id) : effect.HasFloat(id);
        if (exists) return id;

        Debug.LogWarning($"{name}: the Visual Effect has no exposed {type.Name} called '{propertyName}'. " +
                         "Check the graph's Blackboard (property name and the Exposed checkbox).", this);
        return -1;
    }

    void Update()
    {
        if (motor == null || effect.visualEffectAsset == null) return;

        KartState state = motor.State;

        if (mode == SwitchMode.WholeEffect)
        {
            bool shouldPlay = playWhen.IsMet(state);
            if (playing != shouldPlay)
            {
                if (shouldPlay) effect.Play(); else effect.Stop();
                playing = shouldPlay;
            }
            return;
        }

        for (int i = 0; i < bools.Count; i++)
        {
            if (boolIds[i] < 0) continue;
            bool value = bools[i].condition.IsMet(state);
            if (lastBools[i] == value) continue;
            effect.SetBool(boolIds[i], value);
            lastBools[i] = value;
        }

        for (int i = 0; i < floats.Count; i++)
        {
            if (floatIds[i] < 0) continue;
            FloatProperty row = floats[i];
            float t = Mathf.InverseLerp(row.sourceRange.x, row.sourceRange.y, ReadSource(row.source));
            float value = Mathf.Lerp(row.outputRange.x, row.outputRange.y, t);
            if (lastFloats[i].HasValue && Mathf.Abs(lastFloats[i].Value - value) < 0.001f) continue;
            effect.SetFloat(floatIds[i], value);
            lastFloats[i] = value;
        }
    }

    float ReadSource(FloatSource source)
    {
        if (!motor.enabled) return 0f; // selection screen / start line: standing still
        switch (source)
        {
            case FloatSource.SpeedFraction: return motor.SpeedFraction;
            case FloatSource.Speed: return Mathf.Abs(motor.ForwardSpeed);
            case FloatSource.Steer: return input != null && input.enabled ? input.SteerInput : 0f;
            case FloatSource.SideSlip: return Mathf.Abs(motor.SidewaysSpeed);
            default: return 0f;
        }
    }
}

/// <summary>Shows a string field as a dropdown of the exposed properties of the sibling Visual Effect.</summary>
public class VfxPropertyNameAttribute : PropertyAttribute
{
    public readonly Type PropertyType;
    public VfxPropertyNameAttribute(Type propertyType) { PropertyType = propertyType; }
}
