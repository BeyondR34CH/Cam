using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AppController : MonoBehaviour, IPointerClickHandler, IDragHandler
{
    private const int MaxCameras = 4;
#if UNITY_EDITOR
    [SerializeField] private bool simulateCameras;
    [SerializeField, Range(0, MaxCameras)] private int simulatedCount = 4;
    private static readonly Color32[] PreviewColors =
    {
        new Color32(33, 97, 168, 255), new Color32(14, 126, 110, 255),
        new Color32(174, 79, 33, 255), new Color32(118, 70, 166, 255)
    };
#endif

    private readonly List<RawImage> displays = new List<RawImage>(MaxCameras);
    private RectTransform panel;
    private bool vertical;

    private void Awake()
    {
        Application.targetFrameRate = 30;
        vertical = PlayerPrefs.GetInt("vertical") == 1;

        // Keep the canvas under this controller so pointer events reach it.
        var canvas = new GameObject("Cameras", typeof(Canvas), typeof(GraphicRaycaster));
        panel = canvas.GetComponent<RectTransform>();
        panel.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
    }

    private void OnEnable()
    {
        StartCoroutine(WatchDevices());
    }

    private IEnumerator WatchDevices()
    {
        var interval = new WaitForSecondsRealtime(2);
        var pending = new List<string>(MaxCameras);
        while (true)
        {
            pending.Clear();
#if UNITY_EDITOR
            if (simulateCameras)
            {
                for (int i = 1; i <= simulatedCount; i++)
                    pending.Add($"Preview {i}");
            }
            else
#endif
            {
                var devices = WebCamTexture.devices;
                for (int i = 0; i < Mathf.Min(devices.Length, MaxCameras); i++)
                    pending.Add(devices[i].name);
            }

            // Keep the user's order and live streams for devices still connected.
            bool changed = false;
            for (int i = displays.Count - 1; i >= 0; i--)
            {
                if (pending.Remove(displays[i].name)) continue;

                Release(displays[i]);
                displays.RemoveAt(i);
                changed = true;
            }

            foreach (var device in pending)
            {
                var display = new GameObject(device, typeof(RawImage)).GetComponent<RawImage>();
                display.rectTransform.SetParent(panel, false);
                displays.Add(display);
                changed = true;
#if UNITY_EDITOR
                if (simulateCameras)
                {
                    CreatePreview(display, displays.Count);
                    continue;
                }
#endif
                var texture = new WebCamTexture(device);
                display.texture = texture;
                texture.Play();
            }

            if (changed) Layout();
            yield return interval;
        }
    }

#if UNITY_EDITOR
    private void CreatePreview(RawImage display, int number)
    {
        display.color = PreviewColors[number - 1];
        var label = new GameObject("Number", typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(display.rectTransform, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.raycastTarget = false;
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMaxSize = 96;
        label.text = number.ToString();
    }
#endif

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right || eventData.dragging) return;

        vertical = !vertical;
        PlayerPrefs.SetInt("vertical", vertical ? 1 : 0);
        Layout();
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        var source = eventData.pointerPressRaycast.gameObject;
        var target = eventData.pointerCurrentRaycast.gameObject;
        if (!source || !target || source == target) return;

        int from = displays.IndexOf(source.GetComponent<RawImage>());
        int to = displays.IndexOf(target.GetComponent<RawImage>());
        if (from < 0 || to < 0) return;

        var display = displays[from];
        displays.RemoveAt(from);
        displays.Insert(to, display);
        Layout();
    }

    private void Layout()
    {
        int columns = displays.Count == 4 ? 2 : (vertical ? 1 : displays.Count);
        int rows = displays.Count == 4 ? 2 : (vertical ? displays.Count : 1);
        for (int i = 0; i < displays.Count; i++)
        {
            int column = vertical ? i / rows : i % columns;
            int row = vertical ? i % rows : i / columns;
            var rect = displays[i].rectTransform;
            rect.anchorMin = new Vector2((float)column / columns, 1f - (float)(row + 1) / rows);
            rect.anchorMax = new Vector2((float)(column + 1) / columns, 1f - (float)row / rows);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    private void Release(RawImage display)
    {
        if (display.texture is WebCamTexture texture)
        {
            texture.Stop();
            Destroy(texture);
        }
        Destroy(display.gameObject);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (var display in displays) Release(display);
        displays.Clear();
    }
}
