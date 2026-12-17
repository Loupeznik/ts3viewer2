import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  getApiV1AudiobotSong,
  getApiV1AudiobotVolume,
  postApiV1AudiobotSongPlay,
  putApiV1AudiobotSongPause,
  putApiV1AudiobotSongStop,
  putApiV1AudiobotVolume,
  type SongDto,
} from "@/api";
import { getErrorMessage } from "@/lib/api";
import { audioBotKeys } from "@/lib/queryKeys";

export function useCurrentSong() {
  return useQuery({
    queryKey: audioBotKeys.song(),
    queryFn: ({ signal }) => getApiV1AudiobotSong({ signal }),
    refetchInterval: 10000,
    staleTime: 9000,
  });
}

export function useVolume() {
  return useQuery({
    queryKey: audioBotKeys.volume(),
    queryFn: ({ signal }) => getApiV1AudiobotVolume({ signal }),
    refetchInterval: 10000,
    staleTime: 9000,
  });
}

function useSongMutation<TVariables>(
  mutationFn: (variables: TVariables) => Promise<SongDto>,
  successMessage: string,
  errorMessage: string,
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: (song) => {
      queryClient.setQueryData(audioBotKeys.song(), song);
      toast.success(successMessage);
    },
    onError: (error) => toast.error(getErrorMessage(error, errorMessage)),
  });
}

export const usePlaySong = () =>
  useSongMutation(
    (link: string) => postApiV1AudiobotSongPlay({ body: { link } }),
    "Song playing",
    "Failed to play song",
  );

export const useStopSong = () =>
  useSongMutation(() => putApiV1AudiobotSongStop(), "Song stopped", "Failed to stop song");

export const usePauseSong = () =>
  useSongMutation(() => putApiV1AudiobotSongPause(), "Playback toggled", "Failed to toggle playback");

export function useSetVolume() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (volume: number) => putApiV1AudiobotVolume({ body: { volume: Math.min(100, Math.max(0, volume)) } }),
    onSuccess: (result) => queryClient.setQueryData(audioBotKeys.volume(), result),
    onError: (error) => toast.error(getErrorMessage(error, "Failed to update volume")),
  });
}
