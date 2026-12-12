using UnityEngine;

/// <summary>
/// Marks a narrative-test location scene (a chapter's place with its levels and sequences taken
/// out): where the player starts in it, and which of its parts to static-batch once loaded, as the
/// chapter's level would have. Set up by NarrativeTestBuilder; read by NarrativeTestPanel.
/// </summary>
public class NarrativeTestLocation : MonoBehaviour
{
    [SerializeField] private string _title;
    [SerializeField] private Transform _spawnPoint;
    [SerializeField] private GameObject[] _batchRoots = new GameObject[0];

    public string Title => _title;
    public Transform SpawnPoint => _spawnPoint;

    /// <summary>Gets the place ready to walk around: doors free to use both ways, fixed geometry batched.</summary>
    public void Prepare()
    {
        foreach (var door in GetComponentsInScene<PassageDoor>())
            door.Unlock();
        foreach (var root in _batchRoots)
            if (root != null)
                StaticGeometryBatcher.Combine(root);
    }

    private T[] GetComponentsInScene<T>() where T : Component
    {
        var found = new System.Collections.Generic.List<T>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            found.AddRange(root.GetComponentsInChildren<T>(true));
        return found.ToArray();
    }

#if UNITY_EDITOR
    public void Setup(string title, Transform spawnPoint, GameObject[] batchRoots)
    {
        _title = title;
        _spawnPoint = spawnPoint;
        _batchRoots = batchRoots;
    }
#endif
}
