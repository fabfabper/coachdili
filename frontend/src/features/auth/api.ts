import {
  type QueryClient,
  queryOptions,
  useMutation,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query';
import { ApiError } from '@/shared/api/ApiError';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type CurrentUser = components['schemas']['CurrentUserDto'];
export type LoginRequest = components['schemas']['LoginRequest'];
export type ForgotPasswordRequest = components['schemas']['ForgotPasswordRequest'];
export type ResetPasswordRequest = components['schemas']['ResetPasswordRequest'];
export type AcceptInvitationRequest = components['schemas']['AcceptInvitationRequest'];

export const authKeys = {
  all: ['auth'] as const,
  currentUser: () => [...authKeys.all, 'me'] as const,
};

/** The signed-in user, or `null` when nobody is signed in (the API answers 401). */
export const currentUserQuery = queryOptions({
  queryKey: authKeys.currentUser(),
  queryFn: async (): Promise<CurrentUser | null> => {
    try {
      return (await unwrap(api.GET('/api/auth/me'))) ?? null;
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) {
        return null;
      }
      throw error;
    }
  },
  staleTime: 5 * 60 * 1000,
});

export function useCurrentUser() {
  return useQuery(currentUserQuery);
}

/** Signs in, drops all cached data of a previous session and returns the new user. */
export function useLogin() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: LoginRequest) => {
      await unwrap(api.POST('/api/auth/login', { body: request }));
      queryClient.clear();
      return queryClient.query(currentUserQuery);
    },
  });
}

export function useLogout() {
  return useMutation({
    mutationFn: () => unwrap(api.POST('/api/auth/logout')),
  });
}

/** Forgets everything cached for the signed-in user; the current user becomes `null`. */
export function clearSession(queryClient: QueryClient) {
  queryClient.clear();
  queryClient.setQueryData(authKeys.currentUser(), null);
}

export function useForgotPassword() {
  return useMutation({
    mutationFn: (request: ForgotPasswordRequest) =>
      unwrap(api.POST('/api/auth/password/forgot', { body: request })),
  });
}

export function useResetPassword() {
  return useMutation({
    mutationFn: (request: ResetPasswordRequest) =>
      unwrap(api.POST('/api/auth/password/reset', { body: request })),
  });
}

/** Sets the first password from the invitation link; the API signs the client in. Returns the new user. */
export function useAcceptInvitation() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: async (request: AcceptInvitationRequest) => {
      await unwrap(api.POST('/api/auth/invitations/accept', { body: request }));
      queryClient.clear();
      return queryClient.query(currentUserQuery);
    },
  });
}

/** Reloads the signed-in user, e.g. after the client changed their preferred language. */
export function invalidateCurrentUser(queryClient: QueryClient) {
  return queryClient.invalidateQueries({ queryKey: authKeys.currentUser() });
}
