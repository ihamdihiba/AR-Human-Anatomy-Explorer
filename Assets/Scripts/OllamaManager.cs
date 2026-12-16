using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Text;
using System;

public class OllamaManager : MonoBehaviour
{
    public string apiUrl =
        "http://localhost:11434/api/generate";

    public string model = "qwen2.5:1.5b";

    [Serializable]
    public class OllamaRequest
    {
        public string model;
        public string prompt;
        public bool stream;
    }

    [Serializable]
    public class OllamaResponse
    {
        public string response;
    }

    public IEnumerator GenerateDescription(
        string partName,
        Action<string> onComplete)
    {
        OllamaRequest data = new OllamaRequest
        {
            model = model,
            prompt = "Explain the anatomy and function of the human "
                + partName
                + " in 3 short, accurate and simple sentences.",
            stream = false
        };

        string json = JsonUtility.ToJson(data);

        using (UnityWebRequest request =
            new UnityWebRequest(apiUrl, "POST"))
        {
            request.uploadHandler =
                new UploadHandlerRaw(
                    Encoding.UTF8.GetBytes(json));

            request.downloadHandler =
                new DownloadHandlerBuffer();

            request.SetRequestHeader(
                "Content-Type", "application/json");

            request.timeout = 120;

            yield return request.SendWebRequest();

            if (request.result ==
                UnityWebRequest.Result.Success)
            {
                OllamaResponse result =
                    JsonUtility.FromJson<OllamaResponse>(
                        request.downloadHandler.text);

                onComplete?.Invoke(result.response);
            }
            else
            {
                Debug.LogError(
                    "Ollama error: " + request.error);

                onComplete?.Invoke(null);
            }
        }
    }

    [ContextMenu("Test AI Connection")]
    public void TestAI()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Enter Play Mode first.");
            return;
        }

        Debug.Log("AI is generating...");

        StartCoroutine(GenerateDescription(
            "Brainstem",
            result => Debug.Log("AI response: " + result)
        ));
    }
}