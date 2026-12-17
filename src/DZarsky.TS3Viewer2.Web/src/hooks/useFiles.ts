import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  deleteApiV1FilesByFullFileName,
  getApiV1Files,
  postApiV1Files,
  putApiV1FilesByFullFileNameRename,
} from "@/api";
import { getErrorMessage } from "@/lib/api";
import { fileKeys } from "@/lib/queryKeys";

export function useFiles() {
  return useQuery({
    queryKey: fileKeys.list(),
    queryFn: ({ signal }) => getApiV1Files({ signal }),
    staleTime: 60000,
  });
}

export function useUploadFiles() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (files: File[]) => postApiV1Files({ body: { files } }),
    onSuccess: (result) => {
      queryClient.invalidateQueries({ queryKey: fileKeys.list() });

      const failed = result.failed ?? [];
      const successful = result.successful ?? [];

      if (successful.length > 0) {
        toast.success(`Uploaded ${successful.join(", ")}`);
      }

      if (failed.length > 0) {
        toast.error(`Rejected ${failed.join(", ")}: only new audio files up to 30 MB are accepted`);
      }
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to upload files")),
  });
}

export function useDeleteFile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (fullFileName: string) => deleteApiV1FilesByFullFileName({ path: { fullFileName } }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: fileKeys.list() });
      toast.success("File deleted");
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to delete file")),
  });
}

export function useRenameFile() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ fullFileName, newFileName }: { fullFileName: string; newFileName: string }) =>
      putApiV1FilesByFullFileNameRename({ path: { fullFileName }, query: { newFileName } }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: fileKeys.list() });
      toast.success("File renamed");
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to rename file")),
  });
}
