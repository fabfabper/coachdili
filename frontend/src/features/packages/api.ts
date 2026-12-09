import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type Product = components['schemas']['PackageDto'];
export type ProductKind = components['schemas']['PackageKind'];
export type ProductStatusFilter = NonNullable<components['schemas']['PackageStatusFilter']>;
export type CreateProductRequest = components['schemas']['CreatePackageRequest'];
export type UpdateProductRequest = components['schemas']['UpdatePackageRequest'];
export type ClientPackage = components['schemas']['ClientPackageDto'];
export type ClientPackageStatus = components['schemas']['ClientPackageStatus'];
export type SellPackageRequest = components['schemas']['SellPackageRequest'];

export const productKeys = {
  all: ['products'] as const,
  list: (status: ProductStatusFilter) => [...productKeys.all, 'list', status] as const,
  detail: (id: string) => [...productKeys.all, 'detail', id] as const,
};

export const clientPackageKeys = {
  all: ['clientPackages'] as const,
  forClient: (clientId: string) => [...clientPackageKeys.all, 'client', clientId] as const,
};

export function useProducts(status: ProductStatusFilter) {
  return useQuery({
    queryKey: productKeys.list(status),
    queryFn: () => unwrap(api.GET('/api/trainer/packages', { params: { query: { status } } })),
  });
}

export function useProduct(id: string) {
  return useQuery({
    queryKey: productKeys.detail(id),
    queryFn: () => unwrap(api.GET('/api/trainer/packages/{id}', { params: { path: { id } } })),
  });
}

function useInvalidateProducts() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: productKeys.all });
}

export function useCreateProduct() {
  const invalidate = useInvalidateProducts();
  return useMutation({
    mutationFn: async (request: CreateProductRequest) => {
      const created = await unwrap(api.POST('/api/trainer/packages', { body: request }));
      if (!created) {
        throw new Error('The API did not return the id of the new product.');
      }
      return created.id;
    },
    onSuccess: invalidate,
  });
}

export function useUpdateProduct(id: string) {
  const invalidate = useInvalidateProducts();
  return useMutation({
    mutationFn: (request: UpdateProductRequest) =>
      unwrap(api.PUT('/api/trainer/packages/{id}', { params: { path: { id } }, body: request })),
    onSuccess: invalidate,
  });
}

export function useSetProductActive(id: string) {
  const invalidate = useInvalidateProducts();
  return useMutation({
    mutationFn: (active: boolean) =>
      active
        ? unwrap(api.POST('/api/trainer/packages/{id}/activate', { params: { path: { id } } }))
        : unwrap(api.POST('/api/trainer/packages/{id}/deactivate', { params: { path: { id } } })),
    onSuccess: invalidate,
  });
}

export function useClientPackages(clientId: string) {
  return useQuery({
    queryKey: clientPackageKeys.forClient(clientId),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/clients/{clientId}/packages', { params: { path: { clientId } } }),
      ),
    // Pickers render before a client is chosen.
    enabled: clientId !== '',
  });
}

function useInvalidateClientPackages(clientId: string) {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: clientPackageKeys.forClient(clientId) });
}

export function useSellPackage(clientId: string) {
  const invalidate = useInvalidateClientPackages(clientId);
  return useMutation({
    mutationFn: (request: SellPackageRequest) =>
      unwrap(
        api.POST('/api/trainer/clients/{clientId}/packages', {
          params: { path: { clientId } },
          body: request,
        }),
      ),
    onSuccess: invalidate,
  });
}

export function useExtendClientPackage(clientId: string) {
  const invalidate = useInvalidateClientPackages(clientId);
  return useMutation({
    mutationFn: ({
      id,
      validUntil,
      version,
    }: {
      id: string;
      validUntil: string;
      version: number;
    }) =>
      unwrap(
        api.POST('/api/trainer/client-packages/{id}/extend', {
          params: { path: { id } },
          body: { validUntil, version },
        }),
      ),
    onSuccess: invalidate,
  });
}

export function useCancelClientPackage(clientId: string) {
  const invalidate = useInvalidateClientPackages(clientId);
  return useMutation({
    mutationFn: ({ id, version }: { id: string; version: number }) =>
      unwrap(
        api.POST('/api/trainer/client-packages/{id}/cancel', {
          params: { path: { id } },
          body: { version },
        }),
      ),
    onSuccess: invalidate,
  });
}
