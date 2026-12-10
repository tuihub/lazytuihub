using System.Collections.ObjectModel;

namespace LazyTuiHub.Sdk.Avalonia;

/// <summary>Reconciles observable view-model collections in place so UI containers, focus, and open flyouts survive refreshes.</summary>
public static class CollectionSync
{
    public static void Reconcile<TItem, TModel, TKey>(
        ObservableCollection<TItem> target,
        IReadOnlyList<TModel> latest,
        Func<TItem, TKey> itemKey,
        Func<TModel, TKey> modelKey,
        Func<TModel, TItem> create,
        Action<TItem, TModel> update,
        IEqualityComparer<TKey>? comparer = null
    )
        where TKey : notnull
    {
        var eq = comparer ?? EqualityComparer<TKey>.Default;
        var active = latest.Select(modelKey).ToHashSet(eq);
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!active.Contains(itemKey(target[i])))
                target.RemoveAt(i);
        }
        for (var i = 0; i < latest.Count; i++)
        {
            var model = latest[i];
            var key = modelKey(model);
            var existing = FindIndex(target, i, key, itemKey, eq);
            if (existing >= 0)
            {
                update(target[existing], model);
                if (existing != i)
                    target.Move(existing, i);
            }
            else
            {
                target.Insert(i, create(model));
            }
        }
    }

    private static int FindIndex<TItem, TKey>(
        ObservableCollection<TItem> target,
        int start,
        TKey key,
        Func<TItem, TKey> itemKey,
        IEqualityComparer<TKey> comparer
    )
    {
        for (var i = start; i < target.Count; i++)
        {
            if (comparer.Equals(itemKey(target[i]), key))
                return i;
        }
        return -1;
    }
}
