using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AppController : MonoBehaviour, IPointerClickHandler, IDragHandler
{
    private const int MaxCameras = 4;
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
            var devices = WebCamTexture.devices;
            pending.Clear();
            for (int i = 0; i < Mathf.Min(devices.Length, MaxCameras); i++)
                pending.Add(devices[i].name);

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
                var texture = new WebCamTexture(device);
                display.texture = texture;
                displays.Add(display);
                texture.Play();
                changed = true;
            }

            if (changed) Layout();
            yield return interval;
        }
    }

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
        var texture = (WebCamTexture)display.texture;
        texture.Stop();
        Destroy(texture);
        Destroy(display.gameObject);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (var display in displays) Release(display);
        displays.Clear();
    }
}
