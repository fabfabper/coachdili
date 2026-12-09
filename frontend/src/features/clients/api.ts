import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type ClientListItem = components['schemas']['ClientListItemDto'];
export type ClientDetails = components['schemas']['ClientDetailsDto'];
export type ClientStatus = components['schemas']['ClientStatus'];
export type InvitationStatus = components['schemas']['InvitationStatus'];
export type ClientStatusFilter = NonNullable<components['schemas']['ClientStatusFilter']>;
export type CreateClientRequest = components['schemas']['CreateClientRequest'];
export type UpdateClientRequest = components['schemas']['UpdateClientRequest'];

export const CLIENTS_PAGE_SIZE = 25;

export interface ClientListParams {
  search: string;
  status: ClientStatusFilter;
  page: number;
}

export const clientKeys = {
  all: ['clients'] as const,
  lists: () => [...clientKeys.all, 'list'] as const,
  list: (params: ClientListParams) => [...clientKeys.lists(), params] as const,
  detail: (id: string) => [...clientKeys.all, 'detail', id] as const,
};

export function useClients(params: ClientListParams) {
  return useQuery({
    queryKey: clientKeys.list(params),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/clients', {
          params: {
            query: {
              search: params.search || undefined,
              status: params.status,
              page: params.page,
              pageSize: CLIENTS_PAGE_SIZE,
            },
          },
        }),
      ),
    // Keep showing the previous page while the next one (or a new search) loads.
    placeholderData: keepPreviousData,
  });
}

/** Upper bound for the client picker (the API's maximum page size); narrow it down with the search. */
export const CLIENT_OPTIONS_LIMIT = 100;

/** Active clients for pickers (e.g. new appointment), sorted like the client list. */
export function useClientOptions(search: string) {
  return useQuery({
    queryKey: [...clientKeys.lists(), 'options', search] as const,
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/clients', {
          params: {
            query: {
              search: search || undefined,
              status: 'Active',
              page: 1,
              pageSize: CLIENT_OPTIONS_LIMIT,
            },
          },
        }),
      ),
    placeholderData: keepPreviousData,
  });
}

export function useClient(id: string) {
  return useQuery({
    queryKey: clientKeys.detail(id),
    queryFn: () => unwrap(api.GET('/api/trainer/clients/{id}', { params: { path: { id } } })),
  });
}

function useInvalidateClients() {
  const queryClient = useQueryClient();
  return () => queryClient.invalidateQueries({ queryKey: clientKeys.all });
}

export function useCreateClient() {
  const invalidate = useInvalidateClients();
  return useMutation({
    /** Resolves to the new client's id. */
    mutationFn: async (request: CreateClientRequest) => {
      const created = await unwrap(api.POST('/api/trainer/clients', { body: request }));
      if (!created) {
        throw new Error('The API did not return the id of the new client.');
      }
      return created.id;
    },
    onSuccess: invalidate,
  });
}

export function useUpdateClient(id: string) {
  const invalidate = useInvalidateClients();
  return useMutation({
    mutationFn: (request: UpdateClientRequest) =>
      unwrap(api.PUT('/api/trainer/clients/{id}', { params: { path: { id } }, body: request })),
    onSuccess: invalidate,
  });
}

export function useArchiveClient(id: string) {
  const invalidate = useInvalidateClients();
  return useMutation({
    mutationFn: () =>
      unwrap(api.POST('/api/trainer/clients/{id}/archive', { params: { path: { id } } })),
    onSuccess: invalidate,
  });
}

export function useReactivateClient(id: string) {
  const invalidate = useInvalidateClients();
  return useMutation({
    mutationFn: () =>
      unwrap(api.POST('/api/trainer/clients/{id}/reactivate', { params: { path: { id } } })),
    onSuccess: invalidate,
  });
}

export function useInviteClient(id: string) {
  const invalidate = useInvalidateClients();
  return useMutation({
    mutationFn: () =>
      unwrap(api.POST('/api/trainer/clients/{id}/invite', { params: { path: { id } } })),
    onSuccess: invalidate,
  });
}
