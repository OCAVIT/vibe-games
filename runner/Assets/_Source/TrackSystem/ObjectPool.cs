using System.Collections.Generic;
using UnityEngine;

namespace TrackSystem
{
    // Пул объектов по префабу. Дорога строится без остановки, и пул избавляет от Instantiate и Destroy на каждом ряду.
    public sealed class ObjectPool
    {
        readonly Transform parent;
        readonly Dictionary<GameObject, Stack<GameObject>> free = new Dictionary<GameObject, Stack<GameObject>>();

        public ObjectPool(Transform parent)
        {
            this.parent = parent;
        }

        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (free.TryGetValue(prefab, out Stack<GameObject> stack) && stack.Count > 0)
            {
                GameObject item = stack.Pop();
                item.transform.SetPositionAndRotation(position, rotation);
                item.SetActive(true);
                return item;
            }
            return Object.Instantiate(prefab, position, rotation, parent);
        }

        public void Release(GameObject prefab, GameObject item)
        {
            item.SetActive(false);
            if (!free.TryGetValue(prefab, out Stack<GameObject> stack))
            {
                stack = new Stack<GameObject>();
                free[prefab] = stack;
            }
            stack.Push(item);
        }
    }
}
