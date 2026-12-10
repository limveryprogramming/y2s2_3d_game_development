using System;
using UnityEngine;

/// <summary>
/// Lightweight, reusable ease-out tween component for smooth pickup, drop, station placement, and tool motion.
/// Cancelling or starting a new tween on the same GameObject supersedes the previous one without firing stale callbacks.
/// </summary>
public class SimpleTween : MonoBehaviour
{
    private enum Mode
    {
        Local,
        World,
        LocalPunch
    }

    private Mode mode;
    private bool active;
    private float elapsed;
    private float duration;
    private float outDuration;
    private float arcHeight;

    private Vector3 startPos;
    private Quaternion startRot;
    private Vector3 endPos;
    private Quaternion endRot;
    private Vector3 restPos;
    private Quaternion restRot = Quaternion.identity;
    private Action onComplete;

    /// <summary>
    /// Stops any active tween on target immediately without invoking its completion callback.
    /// </summary>
    public static void Cancel(GameObject target)
    {
        if (target == null) return;
        SimpleTween tween = target.GetComponent<SimpleTween>();
        if (tween == null) return;
        tween.active = false;
        tween.onComplete = null;
    }

    /// <summary>
    /// Smoothly eases target's localPosition and localRotation toward endLocalPos/endLocalRot with an optional vertical arc.
    /// </summary>
    public static void TweenLocal(
        GameObject target,
        Vector3 endLocalPos,
        Quaternion endLocalRot,
        float duration,
        float arcHeight = 0f,
        Action onComplete = null)
    {
        if (target == null) return;
        if (duration <= 0f)
        {
            Cancel(target);
            target.transform.SetLocalPositionAndRotation(endLocalPos, endLocalRot);
            onComplete?.Invoke();
            return;
        }

        SimpleTween tween = GetOrAdd(target);
        tween.Begin(Mode.Local, target.transform.localPosition, target.transform.localRotation,
                    endLocalPos, endLocalRot, duration, 0f, arcHeight, onComplete);
    }

    /// <summary>
    /// Smoothly eases target's world position and rotation toward endWorldPos/endWorldRot with an optional vertical arc.
    /// </summary>
    public static void TweenWorld(
        GameObject target,
        Vector3 endWorldPos,
        Quaternion endWorldRot,
        float duration,
        float arcHeight = 0f,
        Action onComplete = null)
    {
        if (target == null) return;
        if (duration <= 0f)
        {
            Cancel(target);
            target.transform.SetPositionAndRotation(endWorldPos, endWorldRot);
            onComplete?.Invoke();
            return;
        }

        SimpleTween tween = GetOrAdd(target);
        tween.Begin(Mode.World, target.transform.position, target.transform.rotation,
                    endWorldPos, endWorldRot, duration, 0f, arcHeight, onComplete);
    }

    /// <summary>
    /// Punches target's local pose out by deltaLocalPos/deltaLocalRot from local origin and returns to local origin.
    /// </summary>
    public static void TweenLocalPunch(
        GameObject target,
        Vector3 deltaLocalPos,
        Quaternion deltaLocalRot,
        float inDuration,
        float outDuration)
    {
        TweenLocalPunch(target, deltaLocalPos, deltaLocalRot, inDuration, outDuration, Vector3.zero, Quaternion.identity);
    }

    /// <summary>
    /// Punches target's local pose out by deltaLocalPos/deltaLocalRot (in parent space) and smoothly returns to restLocalPos/restLocalRot.
    /// Ideal for pouring bottles/seasonings and knife chopping in hand.
    /// </summary>
    public static void TweenLocalPunch(
        GameObject target,
        Vector3 deltaLocalPos,
        Quaternion deltaLocalRot,
        float inDuration,
        float outDuration,
        Vector3 restLocalPos,
        Quaternion restLocalRot)
    {
        if (target == null) return;
        if (inDuration <= 0f && outDuration <= 0f)
        {
            Cancel(target);
            target.transform.SetLocalPositionAndRotation(restLocalPos, restLocalRot);
            return;
        }

        SimpleTween tween = GetOrAdd(target);
        tween.restPos = restLocalPos;
        tween.restRot = restLocalRot;
        tween.Begin(Mode.LocalPunch, target.transform.localPosition, target.transform.localRotation,
                    restLocalPos + deltaLocalPos, deltaLocalRot * restLocalRot,
                    Mathf.Max(0.01f, inDuration), Mathf.Max(0.01f, outDuration), 0f, null);
    }

    private static SimpleTween GetOrAdd(GameObject target)
    {
        SimpleTween tween = target.GetComponent<SimpleTween>();
        return tween != null ? tween : target.AddComponent<SimpleTween>();
    }

    private void Begin(
        Mode newMode,
        Vector3 fromPos,
        Quaternion fromRot,
        Vector3 toPos,
        Quaternion toRot,
        float dur,
        float outDur,
        float arc,
        Action completeCallback)
    {
        mode = newMode;
        startPos = fromPos;
        startRot = fromRot;
        endPos = toPos;
        endRot = toRot;
        duration = dur;
        outDuration = outDur;
        arcHeight = arc;
        elapsed = 0f;
        onComplete = completeCallback;
        active = true;
    }

    private void Update()
    {
        if (!active)
        {
            Destroy(this);
            return;
        }

        elapsed += Time.deltaTime;

        if (mode == Mode.LocalPunch)
        {
            UpdatePunch();
            return;
        }

        float t = Mathf.Clamp01(elapsed / duration);
        float eased = EaseOutCubic(t);
        float arc = 4f * t * (1f - t) * arcHeight;

        Vector3 pos = Vector3.LerpUnclamped(startPos, endPos, eased) + Vector3.up * arc;
        Quaternion rot = Quaternion.SlerpUnclamped(startRot, endRot, eased);

        if (mode == Mode.Local) transform.SetLocalPositionAndRotation(pos, rot);
        else transform.SetPositionAndRotation(pos, rot);

        if (t >= 1f) Complete();
    }

    private void UpdatePunch()
    {
        float total = duration + outDuration;
        if (elapsed <= duration)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EaseOutCubic(t);
            transform.SetLocalPositionAndRotation(
                Vector3.LerpUnclamped(startPos, endPos, eased),
                Quaternion.SlerpUnclamped(startRot, endRot, eased));
        }
        else
        {
            float t = Mathf.Clamp01((elapsed - duration) / outDuration);
            float eased = EaseOutCubic(t);
            transform.SetLocalPositionAndRotation(
                Vector3.LerpUnclamped(endPos, restPos, eased),
                Quaternion.SlerpUnclamped(endRot, restRot, eased));

            if (elapsed >= total)
            {
                transform.SetLocalPositionAndRotation(restPos, restRot);
                Complete();
            }
        }
    }

    private void Complete()
    {
        Action cb = onComplete;
        onComplete = null;
        active = false;

        cb?.Invoke();

        if (!active) Destroy(this);
    }

    private static float EaseOutCubic(float t)
    {
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }
}
