import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type ShopItem = components['schemas']['ShopItemDto'];
export type MyOrder = components['schemas']['MyOrderDto'];
export type MyPackage = components['schemas']['MyPackageDto'];
export type MyPayment = components['schemas']['MyPaymentDto'];

export const MY_PAYMENTS_PAGE_SIZE = 10;

/** docs/frontend.md §6: poll the order every 2 s for about 30 s. */
export const ORDER_POLL_INTERVAL_MS = 2000;
export const ORDER_POLL_TIMEOUT_MS = 30_000;

export const shopKeys = {
  all: ['shop'] as const,
  items: () => [...shopKeys.all, 'items'] as const,
  order: (id: string) => [...shopKeys.all, 'order', id] as const,
};

/** Everything of the signed-in client lives under `['me']` (also the appointments feature's keys). */
export const myKeys = {
  all: ['me'] as const,
  packages: ['me', 'packages'] as const,
  payments: ['me', 'payments'] as const,
  paymentsPage: (page: number) => [...myKeys.payments, page] as const,
};

export function useShop(enabled: boolean) {
  return useQuery({
    queryKey: shopKeys.items(),
    queryFn: () => unwrap(api.GET('/api/me/shop')),
    enabled,
  });
}

export function useCreateOrder() {
  return useMutation({
    mutationFn: async (packageId: string) => {
      const created = await unwrap(api.POST('/api/me/orders', { body: { packageId } }));
      if (!created) {
        throw new Error('The API did not return a checkout URL.');
      }
      return created;
    },
  });
}

/**
 * The order, polled while it is pending (the success page must not trust the redirect alone).
 * Polling stops when the order is no longer pending or after `ORDER_POLL_TIMEOUT_MS`.
 */
export function useMyOrder(id: string, pollingSince: number) {
  return useQuery({
    queryKey: shopKeys.order(id),
    queryFn: () => unwrap(api.GET('/api/me/orders/{id}', { params: { path: { id } } })),
    enabled: id !== '',
    refetchInterval: (query) =>
      query.state.data?.status === 'Pending' && Date.now() - pollingSince < ORDER_POLL_TIMEOUT_MS
        ? ORDER_POLL_INTERVAL_MS
        : false,
  });
}

export function useCancelOrder() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) =>
      unwrap(api.POST('/api/me/orders/{id}/cancel', { params: { path: { id } } })),
    onSettled: (_data, _error, id) =>
      queryClient.invalidateQueries({ queryKey: shopKeys.order(id) }),
  });
}

export function useMyPackages() {
  return useQuery({
    queryKey: myKeys.packages,
    queryFn: () => unwrap(api.GET('/api/me/packages')),
  });
}

export function useMyPayments(page: number) {
  return useQuery({
    queryKey: myKeys.paymentsPage(page),
    queryFn: () =>
      unwrap(
        api.GET('/api/me/payments', {
          params: { query: { page, pageSize: MY_PAYMENTS_PAGE_SIZE } },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}

/** After a purchase the client's packages, payments and (book & pay) appointments have changed. */
export function useRefreshMyPurchases() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: myKeys.all });
}
