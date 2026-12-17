using System.Collections.Generic;
using UnityEngine;

public class GhostEntity : MonoBehaviour
{
    [SerializeField] private GhostData data = new GhostData();
    [SerializeField, Min(0f)] private float hoverHeight = 0.12f;
    [SerializeField, Min(0f)] private float hoverSpeed = 1.5f;

    public GhostData Data => data;

    private Vector3 anchorPosition;
    private Camera activeCamera;
    private readonly HashSet<Material> ownedMaterials = new HashSet<Material>();

    private void Awake()
    {
        anchorPosition = transform.position;
        activeCamera = Camera.main;
    }

    public void Initialize(GhostData ghostData)
    {
        data = ghostData.Copy();
        gameObject.name = data.DisplayName;
        anchorPosition = transform.position;
    }

    public void OwnMaterial(Material material)
    {
        if (material != null)
        {
            ownedMaterials.Add(material);
        }
    }

    private void Update()
    {
        if (activeCamera == null)
        {
            activeCamera = Camera.main;
        }

        if (activeCamera != null)
        {
            Vector3 direction = activeCamera.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }
        }

        transform.position = anchorPosition + Vector3.up * (Mathf.Sin(Time.time * hoverSpeed) * hoverHeight * transform.localScale.y);
    }

    private void OnDestroy()
    {
        foreach (Material material in ownedMaterials)
        {
            if (material == null)
            {
                continue;
            }

            if (Application.isPlaying)
            {
                Destroy(material);
            }
            else
            {
                DestroyImmediate(material);
            }
        }
    }
}
