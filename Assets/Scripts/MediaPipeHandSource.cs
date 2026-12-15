using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Debug = UnityEngine.Debug;
using Mp = Mediapipe;
using VisionMode = Mediapipe.Tasks.Vision.Core.RunningMode;

/// Camera frames -> MediaPipe Hand Landmarker -> HandGestureTracker.
/// On the phone it reads ARCore's camera. A webcam is used only in the Editor.
public class MediaPipeHandSource : MonoBehaviour
{
    [SerializeField] private HandGestureTracker tracker;
    [SerializeField] private ARCameraManager cameraManager;
    [SerializeField] private string modelFile = "hand_landmarker.bytes";
    [SerializeField] private float detectionsPerSecond = 15f;
    [SerializeField] private int inputLongSide = 480;
    [Tooltip("Add 90/180/270 if the hand appears turned on your phone")]
    [SerializeField] private int extraRotation = 0;
    [SerializeField] private bool useWebcamInEditor = true;
    [SerializeField] private bool drawLandmarks = true;

    private HandLandmarker landmarker;
    private HandLandmarkerResult result;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Vector2[] screenPoints = new Vector2[21];
    private NativeArray<byte> converted, upright;
    private WebCamTexture webcam;
    private Color32[] webcamPixels;
    private long lastTimestamp = -1;
    private float nextDetection;
    private bool handVisible;

    private IEnumerator Start()
    {
        string path = Path.Combine(Application.streamingAssetsPath, modelFile);
        if (!path.Contains("://")) path = "file://" + path;

        using (var request = UnityWebRequest.Get(path))
        {
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"Hand model not loaded from {path}: {request.error}");
                yield break;
            }

            var options = new HandLandmarkerOptions(
                new Mp.Tasks.Core.BaseOptions(
                    Mp.Tasks.Core.BaseOptions.Delegate.CPU,
                    modelAssetBuffer: request.downloadHandler.data),
                runningMode: VisionMode.VIDEO,
                numHands: 1);
            landmarker = HandLandmarker.CreateFromOptions(options);
        }
        result = HandLandmarkerResult.Alloc(1);

#if UNITY_EDITOR
        if (useWebcamInEditor)
        {
            webcam = new WebCamTexture(640, 480, 30);
            webcam.Play();
        }
#endif
    }

    private void OnEnable()
    {
        if (cameraManager != null) cameraManager.frameReceived += OnFrame;
    }

    private void OnDisable()
    {
        if (cameraManager != null) cameraManager.frameReceived -= OnFrame;
    }

    private bool Ready()
    {
        if (landmarker == null || Time.unscaledTime < nextDetection) return false;
        nextDetection = Time.unscaledTime + 1f / detectionsPerSecond;
        return true;
    }

    // ---------- Phone: ARCore camera ----------
    private unsafe void OnFrame(ARCameraFrameEventArgs args)
    {
        if (webcam != null || !Ready()) return;
        if (!cameraManager.TryAcquireLatestCpuImage(out XRCpuImage cpuImage)) return;

        int width, height;
        using (cpuImage) // always released, or ARCore runs out of images
        {
            float scale = Mathf.Min(1f, (float)inputLongSide / Mathf.Max(cpuImage.width, cpuImage.height));
            width = Mathf.RoundToInt(cpuImage.width * scale);
            height = Mathf.RoundToInt(cpuImage.height * scale);

            var parameters = new XRCpuImage.ConversionParams
            {
                inputRect = new RectInt(0, 0, cpuImage.width, cpuImage.height),
                outputDimensions = new Vector2Int(width, height),
                outputFormat = TextureFormat.RGBA32,
                transformation = XRCpuImage.Transformation.None
            };
            Resize(ref converted, cpuImage.GetConvertedDataSize(parameters));
            cpuImage.Convert(parameters, new IntPtr(converted.GetUnsafePtr()), converted.Length);
        }

        int rotation = (SensorToScreenRotation() + extraRotation) % 360;
        Rotate(width, height, rotation, out int w, out int h);
        Detect(w, h);
    }

    private static int SensorToScreenRotation()
    {
        switch (Screen.orientation)
        {
            case ScreenOrientation.LandscapeLeft: return 0;
            case ScreenOrientation.LandscapeRight: return 180;
            case ScreenOrientation.PortraitUpsideDown: return 270;
            default: return 90; // portrait
        }
    }

    /// Rotates 'converted' clockwise into 'upright'.
    private void Rotate(int width, int height, int degrees, out int outWidth, out int outHeight)
    {
        bool swap = degrees == 90 || degrees == 270;
        outWidth = swap ? height : width;
        outHeight = swap ? width : height;
        Resize(ref upright, width * height * 4);

        var source = converted.Reinterpret<uint>(1);   // one uint per RGBA pixel
        var target = upright.Reinterpret<uint>(1);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int tx, ty;
                switch (degrees)
                {
                    case 90: tx = height - 1 - y; ty = x; break;
                    case 180: tx = width - 1 - x; ty = height - 1 - y; break;
                    case 270: tx = y; ty = width - 1 - x; break;
                    default: tx = x; ty = y; break;
                }
                target[ty * outWidth + tx] = source[y * width + x];
            }
        }
    }

    // ---------- Editor only: laptop webcam ----------
    private void Update()
    {
        if (webcam == null || !webcam.didUpdateThisFrame || webcam.width < 100 || !Ready()) return;

        int width = webcam.width, height = webcam.height;
        if (webcamPixels == null || webcamPixels.Length != width * height) webcamPixels = new Color32[width * height];
        webcam.GetPixels32(webcamPixels);
        Resize(ref upright, width * height * 4);
        var target = upright.Reinterpret<Color32>(1);
        // Unity rows start at the bottom, MediaPipe rows at the top. Also mirror, like a selfie.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                target[y * width + x] = webcamPixels[(height - 1 - y) * width + (width - 1 - x)];
        Detect(width, height);
    }

    // ---------- Detection ----------
    private void Detect(int width, int height)
    {
        long timestamp = Math.Max(clock.ElapsedMilliseconds, lastTimestamp + 1); // must always increase
        lastTimestamp = timestamp;

        using var image = new Mp.Image(Mp.ImageFormat.Types.Format.Srgba, width, height, width * 4, upright);
        handVisible = landmarker.TryDetectForVideo(image, timestamp, null, ref result)
                      && result.handLandmarks.Count > 0;

        if (!handVisible)
        {
            tracker.ProcessNoHand();
            return;
        }

        var hand = result.handLandmarks[0].landmarks;
        // The camera picture is scaled to fill the screen, so one side is cropped.
        float fill = Mathf.Max((float)Screen.width / width, (float)Screen.height / height);
        float offsetX = (Screen.width - width * fill) * 0.5f;
        float offsetY = (Screen.height - height * fill) * 0.5f;
        for (int i = 0; i < 21; i++)
        {
            screenPoints[i] = new Vector2(
                offsetX + hand[i].x * width * fill,
                offsetY + (1f - hand[i].y) * height * fill);
        }
        tracker.ProcessHand(screenPoints);
    }

    private void OnGUI()
    {
        if (!drawLandmarks || !handVisible) return;
        for (int i = 0; i < 21; i++)
        {
            float size = i == 8 ? 28f : 14f;
            GUI.color = i == 8 ? Color.red : Color.green;
            GUI.DrawTexture(new Rect(screenPoints[i].x - size / 2, Screen.height - screenPoints[i].y - size / 2, size, size),
                Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    private static void Resize(ref NativeArray<byte> array, int length)
    {
        if (array.IsCreated && array.Length == length) return;
        if (array.IsCreated) array.Dispose();
        array = new NativeArray<byte>(length, Allocator.Persistent);
    }

    private void OnDestroy()
    {
        if (webcam != null) webcam.Stop();
        landmarker?.Close();
        if (converted.IsCreated) converted.Dispose();
        if (upright.IsCreated) upright.Dispose();
    }
}
