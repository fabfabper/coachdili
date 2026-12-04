import { queryOptions, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { invalidateCurrentUser } from '@/features/auth';
import { api, unwrap } from '@/shared/api/client';
import type { components } from '@/shared/api/schema';

export type PracticeSettings = components['schemas']['PracticeSettingsDetailsDto'];
export type UpdatePracticeSettingsRequest = components['schemas']['UpdatePracticeSettingsRequest'];
export type PublicSettings = components['schemas']['PublicSettingsDto'];

export const settingsKeys = {
  all: ['settings'] as const,
  practice: () => [...settingsKeys.all, 'practice'] as const,
  public: () => [...settingsKeys.all, 'public'] as const,
};

/** Non-sensitive settings for everyone (practice name, feature flags). Loaded once at startup. */
export const publicSettingsQuery = queryOptions({
  queryKey: settingsKeys.public(),
  queryFn: () => unwrap(api.GET('/api/public/settings')),
  staleTime: 5 * 60 * 1000,
});

export function usePublicSettings() {
  return useQuery(publicSettingsQuery);
}

export function usePracticeSettings() {
  return useQuery({
    queryKey: settingsKeys.practice(),
    queryFn: () => unwrap(api.GET('/api/trainer/settings')),
    // Refetching while the trainer edits would only cause confusion; conflicts are detected on save (409).
    refetchOnWindowFocus: false,
  });
}

export function useUpdatePracticeSettings() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdatePracticeSettingsRequest) =>
      unwrap(api.PUT('/api/trainer/settings', { body: request })),
    onSuccess: async (saved) => {
      queryClient.setQueryData(settingsKeys.practice(), saved);
      await queryClient.invalidateQueries({ queryKey: settingsKeys.public() });
    },
  });
}

export type MyProfile = components['schemas']['MyProfileDto'];
export type UpdateMyProfileRequest = components['schemas']['UpdateMyProfileRequest'];

export const profileKeys = {
  all: ['profile'] as const,
  mine: () => [...profileKeys.all, 'mine'] as const,
};

/** The signed-in client's own profile. */
export function useMyProfile() {
  return useQuery({
    queryKey: profileKeys.mine(),
    queryFn: () => unwrap(api.GET('/api/me/profile')),
  });
}

export function useUpdateMyProfile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateMyProfileRequest) =>
      unwrap(api.PUT('/api/me/profile', { body: request })),
    onSuccess: async () => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: profileKeys.mine() }),
        // The preferred language is also part of /api/auth/me.
        invalidateCurrentUser(queryClient),
      ]);
    },
  });
}
