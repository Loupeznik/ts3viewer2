export const pagePermissions = {
  files: ["AudioBotAdmin", "ServerAdmin"],
  clients: ["ClientAdmin", "ServerAdmin"],
  channels: ["ChannelAdmin", "ServerAdmin"],
  server: ["ServerAdmin"],
  users: ["ApiUserAdmin"],
} as const satisfies Record<string, readonly string[]>;
