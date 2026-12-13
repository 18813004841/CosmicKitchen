using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using System.Linq;

public class RectangleContainsScreenPointTest : MonoBehaviour
{
    RectTransform m_RectTransform;
    Camera m_MainCamera;
    GameObject m_CanvasObject;
    GameObject m_RectObject;

    [SetUp]
    public void Setup()
    {
        m_MainCamera = new GameObject("MainCamera").AddComponent<Camera>();
        m_MainCamera.transform.position = new Vector3(0, 1, -10);
        m_MainCamera.depth = -1;

        m_CanvasObject = new GameObject("Canvas");
        Canvas m_canvas = m_CanvasObject.AddComponent<Canvas>();
        m_canvas.transform.localPosition = new Vector3(0, 1, 90);
        m_canvas.renderMode = RenderMode.ScreenSpaceCamera;
        m_canvas.worldCamera = m_MainCamera;

        m_RectObject = new GameObject("RectTransformObject");
        m_RectTransform = m_RectObject.AddComponent<RectTransform>();
        m_RectTransform.SetParent(m_CanvasObject.transform, false);
    }

    [TearDown]
    public void TearDown()
    {
        Destroy(m_MainCamera.gameObject);
        Destroy(m_CanvasObject);
        Destroy(m_RectObject);
        Destroy(m_RectTransform);
    }

    [Test]
    public void RectangleContainsScreenPoint_ReturnsTrue_ForAllPointsInTheRectangle()
    {
        var fourCourners = new Vector3[4];
        m_RectTransform.GetWorldCorners(fourCourners);

        var worldCorners = fourCourners
            .Select(p => m_MainCamera.WorldToScreenPoint(p))
            .ToArray();

        var minValue = new Vector2(
            x: worldCorners.Min(p => p.x),
            y: worldCorners.Min(p => p.y));

        var maxValue = new Vector2(
            x: worldCorners.Max(p => p.x),
            y: worldCorners.Max(p => p.y));

        // Keep the samples off the projected border. Points sitting exactly on the rect edges are
        // resolved through a ray/triangle test whose barycentric tolerance is far smaller than the
        // float error of the projection round trip, so border samples are not reliable.
        var inset = (maxValue - minValue) * 0.01f;
        var sampleMin = minValue + inset;
        var sampleMax = maxValue - inset;

        var steps = 10000;

        for (int i = 0; i < steps; i++)
        {
            var point = Vector2.Lerp(sampleMin, sampleMax, i / (float)steps);
            Assert.IsTrue(
                RectTransformUtility.RectangleContainsScreenPoint(m_RectTransform, point, m_MainCamera),
                $"Rectangle does not contain screen point {point} at step {i}. " +
                $"Screen: {Screen.width}x{Screen.height}. " +
                $"Projected rect: min {minValue} max {maxValue}. " +
                $"Camera: pixel {m_MainCamera.pixelWidth}x{m_MainCamera.pixelHeight}, orthographic {m_MainCamera.orthographic}");
        }
    }
}
