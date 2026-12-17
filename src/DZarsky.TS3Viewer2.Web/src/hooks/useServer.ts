import { useMutation, useQuery } from "@tanstack/react-query";
import { toast } from "sonner";
import { getApiV1ServerGroups, getApiV1ServerInfo, postApiV1ServerMessagesGlobal } from "@/api";
import { getErrorMessage } from "@/lib/api";
import { serverKeys } from "@/lib/queryKeys";

export function useServerInfo() {
  return useQuery({
    queryKey: serverKeys.info(),
    queryFn: ({ signal }) => getApiV1ServerInfo({ signal }),
    refetchInterval: 60000,
    staleTime: 54000,
  });
}

export function useServerGroups(enabled = true) {
  return useQuery({
    queryKey: serverKeys.groups(),
    queryFn: ({ signal }) => getApiV1ServerGroups({ signal }),
    staleTime: 300000,
    enabled,
  });
}

export function useSendGlobalMessage() {
  return useMutation({
    mutationFn: (message: string) => postApiV1ServerMessagesGlobal({ body: { message } }),
    onSuccess: () => toast.success("Message sent"),
    onError: (error) => toast.error(getErrorMessage(error, "Failed to send message")),
  });
}
