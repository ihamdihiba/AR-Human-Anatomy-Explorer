using System;
using UnityEngine;

public enum HandPose { None, Fist, Point, TwoFingers, Open, Other }

[Serializable]
public class GestureSettings
{
    [Tooltip("Frames a pose must repeat before it counts")]
    public int stableFrames = 3;
    [Tooltip("tip-to-wrist / middle-joint-to-wrist above this = finger extended")]
    public float extendedRatio = 1.15f;
    [Tooltip("same ratio below this = finger curled")]
    public float curledRatio = 1.05f;
    [Tooltip("Max seconds between leaving a fist and showing an open hand (and the reverse)")]
    public float transitionWindow = 1.0f;
    [Tooltip("Seconds the index finger must stay still to select")]
    public float pointDwell = 0.6f;
    [Tooltip("Allowed wobble while pointing, as a fraction of screen height")]
    public float pointRadius = 0.04f;
    [Tooltip("Ignore two-finger movement smaller than this many pixels per frame")]
    public float rotateDeadzone = 3f;
    [Tooltip("Seconds without a hand before everything resets")]
    public float lostHandGrace = 0.4f;
}

/// Turns 21 hand landmarks (in screen pixels) into gestures. No MediaPipe or AR code here.
public class GestureInterpreter
{
    public event Action<Vector2> IndexPoint;
    public event Action<Vector2> TwoFingerRotate;
    public event Action OpenHandExplode;
    public event Action CloseFistReassemble;
    public event Action<HandPose> PoseChanged;

    public HandPose Pose { get; private set; } = HandPose.None;

    private readonly GestureSettings s;
    private HandPose candidate = HandPose.None;
    private int candidateFrames;
    private float lastSeen = -999f, lastFist = -999f, lastOpen = -999f;
    private bool pointArmed, pointFired, hasRotatePrevious;
    private Vector2 pointAnchor, rotatePrevious;
    private float pointStart;

    public GestureInterpreter(GestureSettings settings) { s = settings; }

    public HandPose Classify(Vector2[] p)
    {
        // index, middle, ring, little: (tip, middle joint). The thumb is ignored on purpose.
        int[] tips = { 8, 12, 16, 20 };
        int[] pips = { 6, 10, 14, 18 };
        int extendedMask = 0, curledMask = 0;
        for (int i = 0; i < 4; i++)
        {
            float tip = Vector2.Distance(p[0], p[tips[i]]);
            float pip = Vector2.Distance(p[0], p[pips[i]]);
            if (tip > pip * s.extendedRatio) extendedMask |= 1 << i;
            else if (tip < pip * s.curledRatio) curledMask |= 1 << i;
        }
        if (curledMask == 0b1111) return HandPose.Fist;
        if (extendedMask == 0b1111) return HandPose.Open;
        if (extendedMask == 0b0001 && curledMask == 0b1110) return HandPose.Point;
        if (extendedMask == 0b0011 && curledMask == 0b1100) return HandPose.TwoFingers;
        return HandPose.Other;
    }

    public void Process(Vector2[] p, float time, float screenHeight)
    {
        if (p == null || p.Length < 21) return;
        lastSeen = time;

        HandPose raw = Classify(p);
        if (raw == candidate) candidateFrames++;
        else { candidate = raw; candidateFrames = 1; }

        if (candidateFrames >= s.stableFrames && candidate != Pose) Enter(candidate, time);

        // Only act while the current frame agrees with the stable pose.
        if (raw != Pose) return;

        if (Pose == HandPose.Fist) lastFist = time;
        if (Pose == HandPose.Open) lastOpen = time;
        if (Pose == HandPose.Point) UpdatePoint(p[8], time, screenHeight);
        if (Pose == HandPose.TwoFingers) UpdateRotate((p[8] + p[12]) * 0.5f);
    }

    public void NoHand(float time)
    {
        if (time - lastSeen > s.lostHandGrace) Reset();
    }

    public void Reset()
    {
        candidate = HandPose.None;
        candidateFrames = 0;
        lastFist = lastOpen = -999f;
        pointArmed = hasRotatePrevious = false;
        if (Pose != HandPose.None) { Pose = HandPose.None; PoseChanged?.Invoke(Pose); }
    }

    private void Enter(HandPose next, float time)
    {
        Pose = next;
        pointArmed = hasRotatePrevious = false;
        PoseChanged?.Invoke(next);

        if (next == HandPose.Open && time - lastFist <= s.transitionWindow)
        {
            lastFist = -999f;
            OpenHandExplode?.Invoke();
        }
        else if (next == HandPose.Fist && time - lastOpen <= s.transitionWindow)
        {
            lastOpen = -999f;
            CloseFistReassemble?.Invoke();
        }
    }

    private void UpdatePoint(Vector2 tip, float time, float screenHeight)
    {
        if (!pointArmed || Vector2.Distance(tip, pointAnchor) > s.pointRadius * screenHeight)
        {
            pointArmed = true;
            pointFired = false;
            pointAnchor = tip;
            pointStart = time;
        }
        else if (!pointFired && time - pointStart >= s.pointDwell)
        {
            pointFired = true;
            IndexPoint?.Invoke(tip);
        }
    }

    private void UpdateRotate(Vector2 center)
    {
        if (hasRotatePrevious)
        {
            Vector2 delta = center - rotatePrevious;
            if (delta.magnitude < s.rotateDeadzone) return; // keep the old point so slow moves add up
            TwoFingerRotate?.Invoke(delta);
        }
        rotatePrevious = center;
        hasRotatePrevious = true;
    }
}
