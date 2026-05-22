import { useRouter, type RouteLocationRaw } from 'vue-router';

/**
 * Returns a goBack function that prefers the browser's previous SPA entry
 * when one exists, falling back to a caller-provided route otherwise.
 *
 * Use the fallback to ensure detail views still navigate somewhere sensible
 * when opened directly via URL (no in-app history).
 */
export function useGoBack(): { goBack: (fallback: RouteLocationRaw) => void } {
  const router = useRouter();

  function goBack(fallback: RouteLocationRaw): void {
    const state = (router.options.history as { state?: { back?: unknown } }).state;
    const back = state?.back;
    const hasInternalBack =
      typeof back === 'string' && back.length > 0 && !back.startsWith('/login');

    if (hasInternalBack) {
      router.back();
    } else {
      router.push(fallback);
    }
  }

  return { goBack };
}
