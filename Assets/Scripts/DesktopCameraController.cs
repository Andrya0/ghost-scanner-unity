using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

[RequireComponent(typeof(Camera))]
public class DesktopCameraController : MonoBehaviour
{
    [SerializeField] private float lookSensitivity = 0.12f;
    [SerializeField] private float moveSpeed = 2.2f;

    private float yaw;
    private float pitch;
    private GameObject demoGrid;
    private Mesh gridMesh;
    private Material gridMaterial;

    private void Awake()
    {
        if (!Application.isEditor)
        {
            enabled = false;
            return;
        }

        TrackedPoseDriver poseDriver = GetComponent<TrackedPoseDriver>();
        if (poseDriver != null)
        {
            poseDriver.enabled = false;
        }

        Vector3 angles = transform.localEulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0f, angles.x);

        Camera camera = GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.04f, 0.065f);
        CreateDemoGrid();
    }

    private void CreateDemoGrid()
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            return;
        }

        const int radius = 14;
        Vector3[] vertices = new Vector3[(radius * 2 + 1) * 4];
        int[] indices = new int[vertices.Length];
        int vertex = 0;
        for (int i = -radius; i <= radius; i++)
        {
            vertices[vertex++] = new Vector3(i, 0f, -radius);
            vertices[vertex++] = new Vector3(i, 0f, radius);
            vertices[vertex++] = new Vector3(-radius, 0f, i);
            vertices[vertex++] = new Vector3(radius, 0f, i);
        }

        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] = i;
        }

        demoGrid = new GameObject("Demo Floor Grid", typeof(MeshFilter), typeof(MeshRenderer));
        demoGrid.transform.position = transform.position - Vector3.up * 1.35f;
        gridMesh = new Mesh { name = "Demo Floor Grid", vertices = vertices };
        gridMesh.SetIndices(indices, MeshTopology.Lines, 0);
        gridMaterial = new Material(shader) { color = new Color(0.12f, 0.22f, 0.28f) };
        demoGrid.GetComponent<MeshFilter>().sharedMesh = gridMesh;
        demoGrid.GetComponent<MeshRenderer>().sharedMaterial = gridMaterial;
    }

    private void OnDestroy()
    {
        if (demoGrid != null) Destroy(demoGrid);
        if (gridMesh != null) Destroy(gridMesh);
        if (gridMaterial != null) Destroy(gridMaterial);
    }

    private void Update()
    {
        if (Mouse.current != null && Mouse.current.rightButton.isPressed)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            yaw += delta.x * lookSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -80f, 80f);
            transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        if (Keyboard.current == null)
        {
            return;
        }

        Vector3 input = Vector3.zero;
        if (Keyboard.current.wKey.isPressed) input += Vector3.forward;
        if (Keyboard.current.sKey.isPressed) input += Vector3.back;
        if (Keyboard.current.aKey.isPressed) input += Vector3.left;
        if (Keyboard.current.dKey.isPressed) input += Vector3.right;
        if (Keyboard.current.eKey.isPressed) input += Vector3.up;
        if (Keyboard.current.qKey.isPressed) input += Vector3.down;

        float speed = Keyboard.current.leftShiftKey.isPressed ? moveSpeed * 2f : moveSpeed;
        transform.Translate(input.normalized * (speed * Time.deltaTime), Space.Self);
    }
}
