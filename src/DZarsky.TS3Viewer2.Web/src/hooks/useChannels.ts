import { useMutation, useQuery } from "@tanstack/react-query";
import { toast } from "sonner";
import { getApiV1ServerChannels, postApiV1ServerChannelsByIdMessage } from "@/api";
import { getErrorMessage } from "@/lib/api";
import { serverKeys } from "@/lib/queryKeys";

export function useChannels() {
  return useQuery({
    queryKey: serverKeys.channels(),
    queryFn: ({ signal }) => getApiV1ServerChannels({ signal }),
    staleTime: 60000,
  });
}

export function useSendChannelMessage() {
  return useMutation({
    mutationFn: ({ id, message }: { id: number; message: string }) =>
      postApiV1ServerChannelsByIdMessage({ path: { id }, body: { message } }),
    onSuccess: () => toast.success("Message sent"),
    onError: (error) => toast.error(getErrorMessage(error, "Failed to send message")),
  });
}
