import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { clientPackageKeys } from '@/features/packages';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type Payment = components['schemas']['PaymentDto'];
export type PaymentMethod = components['schemas']['PaymentMethod'];
export type RecordPaymentRequest = components['schemas']['RecordPaymentRequest'];
export type OrderListItem = components['schemas']['OrderListItemDto'];
export type OrderStatus = components['schemas']['OrderStatus'];

export const PAYMENTS_PAGE_SIZE = 10;
export const ORDERS_PAGE_SIZE = 25;

export interface OrderListParams {
  status: OrderStatus | undefined;
  page: number;
}

export const paymentKeys = {
  all: ['payments'] as const,
  forClient: (clientId: string) => [...paymentKeys.all, 'client', clientId] as const,
  page: (clientId: string, page: number) => [...paymentKeys.forClient(clientId), page] as const,
};

export const orderKeys = {
  all: ['orders'] as const,
  list: (params: OrderListParams) => [...orderKeys.all, 'list', params] as const,
};

export function useClientPayments(clientId: string, page: number) {
  return useQuery({
    queryKey: paymentKeys.page(clientId, page),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/clients/{clientId}/payments', {
          params: { path: { clientId }, query: { page, pageSize: PAYMENTS_PAGE_SIZE } },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}

/** Payments change the paid and outstanding amounts of the client's packages too. */
function useInvalidateClientMoney(clientId: string) {
  const queryClient = useQueryClient();
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: paymentKeys.forClient(clientId) }),
      queryClient.invalidateQueries({ queryKey: clientPackageKeys.forClient(clientId) }),
    ]);
}

export function useRecordPayment(clientId: string) {
  const invalidate = useInvalidateClientMoney(clientId);
  return useMutation({
    mutationFn: (request: RecordPaymentRequest) =>
      unwrap(
        api.POST('/api/trainer/clients/{clientId}/payments', {
          params: { path: { clientId } },
          body: request,
        }),
      ),
    onSuccess: invalidate,
  });
}

export function useVoidPayment(clientId: string) {
  const invalidate = useInvalidateClientMoney(clientId);
  return useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) =>
      unwrap(
        api.POST('/api/trainer/payments/{id}/void', { params: { path: { id } }, body: { reason } }),
      ),
    onSuccess: invalidate,
  });
}

export function useOrders(params: OrderListParams) {
  return useQuery({
    queryKey: orderKeys.list(params),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/orders', {
          params: {
            query: { status: params.status, page: params.page, pageSize: ORDERS_PAGE_SIZE },
          },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}
