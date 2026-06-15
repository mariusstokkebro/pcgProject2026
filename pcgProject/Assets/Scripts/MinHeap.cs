using UnityEngine;
using System.Collections.Generic;
public class MinHeap<T>
{
    private readonly List<(T item, float priority)> heap = new();

    public int Count => heap.Count;

    public void Enqueue(T item, float priority)
    {
        heap.Add((item, priority));
        HeapifyUp(heap.Count - 1);
    }

    public T Dequeue()
    {
        T result = heap[0].item;

        heap[0] = heap[^1];
        heap.RemoveAt(heap.Count - 1);

        if (heap.Count > 0)
            HeapifyDown(0);

        return result;
    }

    private void HeapifyUp(int i)
    {
        while (i > 0)
        {
            int parent = (i - 1) / 2;

            if (heap[parent].priority <= heap[i].priority)
                break;

            (heap[parent], heap[i]) = (heap[i], heap[parent]);
            i = parent;
        }
    }

    private void HeapifyDown(int i)
    {
        while (true)
        {
            int left = i * 2 + 1;
            int right = i * 2 + 2;
            int smallest = i;

            if (left < heap.Count &&
                heap[left].priority < heap[smallest].priority)
                smallest = left;

            if (right < heap.Count &&
                heap[right].priority < heap[smallest].priority)
                smallest = right;

            if (smallest == i)
                break;

            (heap[smallest], heap[i]) = (heap[i], heap[smallest]);
            i = smallest;
        }
    }
}
