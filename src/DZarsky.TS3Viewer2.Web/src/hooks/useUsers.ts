import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  deleteApiV1UsersByUserId,
  getApiV1Users,
  postApiV1Users,
  postApiV1UsersRegistrationCode,
  putApiV1UsersByUserId,
  type UserDto,
  type UserInfoDto,
} from "@/api";
import { getErrorMessage } from "@/lib/api";
import { userKeys } from "@/lib/queryKeys";

export function useUsers() {
  return useQuery({
    queryKey: userKeys.list(),
    queryFn: ({ signal }) => getApiV1Users({ query: { onlyActive: false }, signal }),
    staleTime: 60000,
  });
}

export function useCreateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (user: UserDto) => postApiV1Users({ body: user }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.list() });
      toast.success("User created");
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to create user")),
  });
}

export function useUpdateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ userId, user }: { userId: number; user: UserInfoDto }) =>
      putApiV1UsersByUserId({ path: { userId }, body: user }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.list() });
      toast.success("User updated");
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to update user")),
  });
}

export function useDeleteUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (userId: number) => deleteApiV1UsersByUserId({ path: { userId } }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: userKeys.list() });
      toast.success("User deleted");
    },
    onError: (error) => toast.error(getErrorMessage(error, "Failed to delete user")),
  });
}

export function useRequestRegistrationCode() {
  return useMutation({
    mutationFn: (login: string) => postApiV1UsersRegistrationCode({ body: { login } }),
    onSuccess: () => toast.success("A code was sent to you as a private message in TeamSpeak"),
    onError: (error) => toast.error(getErrorMessage(error, "Failed to send the registration code")),
  });
}

export function useRegister() {
  return useMutation({
    mutationFn: (user: UserDto) => postApiV1Users({ body: user }),
    onError: (error) => toast.error(getErrorMessage(error, "Failed to register")),
  });
}
