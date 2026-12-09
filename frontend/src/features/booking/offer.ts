import type { MyPackage, ShopItem } from '@/features/shop';
import type { BookingChoice } from './api';

/** What the client books: a credit of one of their packages, or a single session to pay online. */
export type Offer =
  | { kind: 'credit'; choice: BookingChoice; clientPackage: MyPackage; durationMinutes: number }
  | { kind: 'pay'; choice: BookingChoice; product: ShopItem; durationMinutes: number };

/** Packages with a credit left that are still (or will become) valid. */
export function usableCredits(packages: readonly MyPackage[], today: string): MyPackage[] {
  return packages.filter(
    (clientPackage) =>
      clientPackage.status === 'Active' &&
      clientPackage.remainingCredits > 0 &&
      (clientPackage.validUntil === null || clientPackage.validUntil >= today),
  );
}

export function singleSessions(items: readonly ShopItem[]): ShopItem[] {
  return items.filter((item) => item.kind === 'SingleSession');
}

export function creditOffer(clientPackage: MyPackage): Offer {
  return {
    kind: 'credit',
    choice: { clientPackageId: clientPackage.id },
    clientPackage,
    durationMinutes: clientPackage.sessionDurationMinutes,
  };
}

export function payOffer(product: ShopItem): Offer {
  return {
    kind: 'pay',
    choice: { packageId: product.id },
    product,
    durationMinutes: product.sessionDurationMinutes,
  };
}

/** Search params that select the offer (and keep the rest of the flow empty). */
export function offerSearch(choice: BookingChoice): string {
  return `?${new URLSearchParams(choice).toString()}`;
}
