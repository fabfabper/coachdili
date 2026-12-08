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

export type Availability = components['schemas']['AvailabilityDto'];
export type AvailabilityRule = components['schemas']['AvailabilityRuleDto'];
export type DayOfWeek = components['schemas']['DayOfWeek'];
export type UpdateAvailabilityRequest = components['schemas']['UpdateAvailabilityRequest'];
export type TimeOff = components['schemas']['TimeOffDto'];
export type TimeOffRequest = components['schemas']['TimeOffRequest'];

/** Upper bound for the upcoming time off shown at once (far above any realistic number). */
export const TIME_OFF_PAGE_SIZE = 100;

export const schedulingKeys = {
  all: ['scheduling'] as const,
  availability: () => [...schedulingKeys.all, 'availability'] as const,
  timeOffs: () => [...schedulingKeys.all, 'time-off'] as const,
};

export function useAvailability() {
  return useQuery({
    queryKey: schedulingKeys.availability(),
    queryFn: () => unwrap(api.GET('/api/trainer/availability')),
    // Like the settings: conflicts are detected on save (409) instead of refetching while editing.
    refetchOnWindowFocus: false,
  });
}

export function useUpdateAvailability() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateAvailabilityRequest) =>
      unwrap(api.PUT('/api/trainer/availability', { body: request })),
    onSuccess: (saved) => {
      queryClient.setQueryData(schedulingKeys.availability(), saved);
    },
  });
}

/** Time off that has not ended yet, soonest first. */
export function useUpcomingTimeOffs() {
  return useQuery({
    queryKey: schedulingKeys.timeOffs(),
    queryFn: () =>
      unwrap(
        api.GET('/api/trainer/time-off', { params: { query: { pageSize: TIME_OFF_PAGE_SIZE } } }),
      ),
  });
}

export function useCreateTimeOff() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: TimeOffRequest) =>
      unwrap(api.POST('/api/trainer/time-off', { body: request })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: schedulingKeys.timeOffs() }),
  });
}

export function useDeleteTimeOff() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) =>
      unwrap(api.DELETE('/api/trainer/time-off/{id}', { params: { path: { id } } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: schedulingKeys.timeOffs() }),
  });
}
