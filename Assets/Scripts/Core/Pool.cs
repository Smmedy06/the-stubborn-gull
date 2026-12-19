using System;
using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    /// <summary>
    /// Object Pool pattern: cannonballs, splashes and foam are created once and reused,
    /// instead of being Instantiated and Destroyed many times a second.
    /// </summary>
    public class Pool<T> where T : Component
    {
        readonly Stack<T> free = new Stack<T>();
        readonly List<T> all = new List<T>();
        readonly Func<T> create;

        public Pool(Func<T> create, int prewarm)
        {
            this.create = create;
            for (int i = 0; i < prewarm; i++)
            {
                var item = NewItem();
                item.gameObject.SetActive(false);
                free.Push(item);
            }
        }

        T NewItem()
        {
            var item = create();
            all.Add(item);
            return item;
        }

        public T Get()
        {
            T item = null;
            while (free.Count > 0 && item == null) item = free.Pop();
            if (item == null) item = NewItem();
            item.gameObject.SetActive(true);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !item.gameObject.activeSelf) return;
            item.gameObject.SetActive(false);
            free.Push(item);
        }

        public void ReleaseAll()
        {
            foreach (var item in all)
                if (item != null && item.gameObject.activeSelf) Release(item);
        }

        public int CountActive
        {
            get
            {
                int n = 0;
                foreach (var item in all) if (item != null && item.gameObject.activeSelf) n++;
                return n;
            }
        }
    }
}
