import { useState } from 'react';
import type { ImageRef } from '../../contracts/generated/shell-snapshot';
import { imageUrl } from './tileView';

// The addresses that did not load. The rows of the program list mount again and again: an image that failed once does not flash in them again.
const failed = new Set<string>();

/** A new program list: App wrote each lost icon again under the same name (AD-26), so each address gets one more try. */
export function forgetFailedImages(): void {
  failed.clear();
}

/** The address of an image, or `null` for no image and for one that did not load; and the handler of `onError` of its `<img>`. */
export function useImage(image: ImageRef): [string | null, () => void] {
  const [, setFailures] = useState(0);
  const url = image === null ? null : imageUrl(image);
  return [
    url !== null && !failed.has(url) ? url : null,
    () => {
      if (url === null) return;
      failed.add(url);
      setFailures((count) => count + 1);
    },
  ];
}
