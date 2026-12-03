// Copyright (c) Files Community
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Files.App.Utils.Storage
{
	/// <param name="Icon">The item's own icon or thumbnail; null when it uses the shared per-extension icon.</param>
	/// <param name="IsFinal">False while a better thumbnail is still being generated.</param>
	public sealed record CachedItemIcon(byte[]? Icon, byte[]? Overlay, bool IsFinal);

	/// <summary>
	/// Keeps per-item icons in memory so rows that scroll back into view, or folders that are revisited,
	/// don't fetch them from the shell again. Keys include the modified time, so changed files miss.
	/// </summary>
	public static class ItemIconCache
	{
		private const long MaxTotalBytes = 96L * 1024 * 1024;
		private const int MaxEntries = 50_000;

		private static readonly ConcurrentDictionary<string, CachedItemIcon> _entries = new(StringComparer.OrdinalIgnoreCase);
		private static readonly ConcurrentQueue<string> _insertionOrder = new();
		private static long _totalBytes;

		public static string GetKey(string path, uint size, float dpi, bool showThumbnails, DateTimeOffset modified)
			=> $"{path}|{size}|{dpi}|{showThumbnails}|{modified.UtcTicks}";

		public static bool TryGet(string key, [NotNullWhen(true)] out CachedItemIcon? entry)
			=> _entries.TryGetValue(key, out entry);

		public static void Set(string key, CachedItemIcon entry)
		{
			var isNewKey = true;
			_entries.AddOrUpdate(key, entry, (_, previous) =>
			{
				isNewKey = false;
				Interlocked.Add(ref _totalBytes, -GetSize(previous));
				return entry;
			});
			Interlocked.Add(ref _totalBytes, GetSize(entry));

			if (isNewKey)
				_insertionOrder.Enqueue(key);

			// Evict the oldest entries first
			while ((Interlocked.Read(ref _totalBytes) > MaxTotalBytes || _entries.Count > MaxEntries) &&
				_insertionOrder.TryDequeue(out var oldest))
			{
				if (_entries.TryRemove(oldest, out var removed))
					Interlocked.Add(ref _totalBytes, -GetSize(removed));
			}
		}

		private static long GetSize(CachedItemIcon entry)
			=> (entry.Icon?.LongLength ?? 0) + (entry.Overlay?.LongLength ?? 0);
	}
}
