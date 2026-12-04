// Copyright (c) Files Community
// SPDX-License-Identifier: MPL-2.0

using Microsoft.UI.Xaml.Media.Imaging;

namespace Files.App.Data.Contracts
{
	internal interface IIconCacheService
	{
		Task<byte[]?> GetIconAsync(string? itemPath, string? extension, bool isFolder, uint size);

		Task<BitmapImage?> GetIconImageAsync(string? itemPath, string? extension, bool isFolder, uint size);

		/// <summary>
		/// Returns the shared icon image only if it is already decoded; never fetches. UI thread only.
		/// </summary>
		BitmapImage? TryGetCachedIconImage(string? extension, bool isFolder, uint size);

		void Clear();
	}
}
