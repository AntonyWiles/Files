// Copyright (c) Files Community
// Licensed under the MIT License.

using Microsoft.UI.Xaml.Media.Imaging;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Files.App.Utils.Storage
{
	/// <param name="Image">The decoded icon or thumbnail shown for the item.</param>
	/// <param name="IsFinal">False while a better thumbnail is still being generated.</param>
	public sealed record CachedItemIcon(BitmapImage Image, BitmapImage? Overlay, bool IsFinal);

	/// <summary>
	/// Keeps decoded per-item icons in memory so rows that scroll back into view, or folders that are revisited,
	/// show their icon immediately without fetching or decoding it again. Keys include the modified time, so changed files miss.
	/// </summary>
	/// <remarks>Images have UI thread affinity; only create and assign them on the main window's dispatcher.</remarks>
	public static class ItemIconCache
	{
		private const long MaxTotalBytes = 192L * 1024 * 1024;
		private const int MaxEntries = 30_000;

		private static readonly ConcurrentDictionary<string, (CachedItemIcon Entry, long Size)> _entries = new(StringComparer.OrdinalIgnoreCase);
		private static readonly ConcurrentQueue<string> _insertionOrder = new();
		private static long _totalBytes;

		public static string GetKey(string path, uint size, float dpi, bool showThumbnails, DateTimeOffset modified)
			=> $"{path}|{size}|{dpi}|{showThumbnails}|{modified.UtcTicks}";

		public static bool TryGet(string key, [NotNullWhen(true)] out CachedItemIcon? entry)
		{
			if (_entries.TryGetValue(key, out var value))
			{
				entry = value.Entry;
				return true;
			}

			entry = null;
			return false;
		}

		public static void Set(string key, CachedItemIcon entry)
		{
			var size = EstimateSize(entry.Image) + EstimateSize(entry.Overlay);
			var isNewKey = true;
			_entries.AddOrUpdate(key, (entry, size), (_, previous) =>
			{
				isNewKey = false;
				Interlocked.Add(ref _totalBytes, -previous.Size);
				return (entry, size);
			});
			Interlocked.Add(ref _totalBytes, size);

			if (isNewKey)
				_insertionOrder.Enqueue(key);

			// Evict the oldest entries first
			while ((Interlocked.Read(ref _totalBytes) > MaxTotalBytes || _entries.Count > MaxEntries) &&
				_insertionOrder.TryDequeue(out var oldest))
			{
				if (_entries.TryRemove(oldest, out var removed))
					Interlocked.Add(ref _totalBytes, -removed.Size);
			}
		}

		// Decoded BGRA size; shared per-extension icons are counted too, which only evicts slightly sooner
		private static long EstimateSize(BitmapImage? image)
			=> image is null ? 0 : (long)image.PixelWidth * image.PixelHeight * 4;
	}
}
