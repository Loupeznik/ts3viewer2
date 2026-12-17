import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  deleteApiV1ServerClientsByDatabaseIdPermissionsByServerGroupId,
  getApiV1ServerClients,
  postApiV1ServerClientsByDatabaseIdPermissions,
  postApiV1ServerClientsByIdBan,
  postApiV1ServerClientsByIdKick,
  postApiV1ServerClientsByIdPoke,
} from "@/api";
import { getErrorMessage } from "@/lib/api";
import { serverKeys } from "@/lib/queryKeys";

export function useClients(withDetails = false) {
  return useQuery({
    queryKey: serverKeys.clients(withDetails),
    queryFn: ({ signal }) => getApiV1ServerClients({ query: { getDetail: withDetails }, signal }),
    refetchInterval: 10000,
    staleTime: 5000,
  });
}

function useClientMutation<TVariables>(
  mutationFn: (variables: TVariables) => Promise<unknown>,
  successMessage: string,
  errorMessage: string,
) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: serverKeys.clientsAll() });
      toast.success(successMessage);
    },
    onError: (error) => toast.error(getErrorMessage(error, errorMessage)),
  });
}

export const useKickClient = () =>
  useClientMutation(
    (id: number) => postApiV1ServerClientsByIdKick({ path: { id } }),
    "Client kicked",
    "Failed to kick client",
  );

export const useBanClient = () =>
  useClientMutation(
    ({ id, duration, reason }: { id: number; duration: number; reason?: string }) =>
      postApiV1ServerClientsByIdBan({ path: { id }, body: { duration, reason } }),
    "Client banned",
    "Failed to ban client",
  );

export const usePokeClient = () =>
  useClientMutation(
    ({ id, message }: { id: number; message: string }) =>
      postApiV1ServerClientsByIdPoke({ path: { id }, body: { message } }),
    "Client poked",
    "Failed to poke client",
  );

export const useAddClientPermission = () =>
  useClientMutation(
    ({ databaseId, serverGroupId }: { databaseId: number; serverGroupId: number }) =>
      postApiV1ServerClientsByDatabaseIdPermissions({ path: { databaseId }, body: { serverGroupId } }),
    "Server group added",
    "Failed to add server group",
  );

export const useRemoveClientPermission = () =>
  useClientMutation(
    ({ databaseId, serverGroupId }: { databaseId: number; serverGroupId: number }) =>
      deleteApiV1ServerClientsByDatabaseIdPermissionsByServerGroupId({ path: { databaseId, serverGroupId } }),
    "Server group removed",
    "Failed to remove server group",
  );
