import {
  ChevronsUp,
  Loader2,
  MessageSquare,
  MicOff,
  MinusCircle,
  Moon,
  MoreHorizontal,
  Plus,
  Trash2,
  User,
  VolumeX,
  X,
} from "lucide-react";
import { useState } from "react";
import { type ClientDto, ClientType } from "@/api";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useAddClientPermission,
  useBanClient,
  useClients,
  useKickClient,
  usePokeClient,
  useRemoveClientPermission,
} from "@/hooks/useClients";
import { useServerGroups } from "@/hooks/useServer";

export const ClientsPage = () => {
  const { data: clients, isLoading, isError } = useClients(true);
  const { data: serverGroups } = useServerGroups();

  const kickClient = useKickClient();
  const banClient = useBanClient();
  const pokeClient = usePokeClient();
  const addPermission = useAddClientPermission();
  const removePermission = useRemoveClientPermission();

  const [pokeTarget, setPokeTarget] = useState<ClientDto | null>(null);
  const [pokeMessage, setPokeMessage] = useState("");
  const [addGroupTarget, setAddGroupTarget] = useState<ClientDto | null>(null);
  const [selectedGroupId, setSelectedGroupId] = useState("");
  const [kickTarget, setKickTarget] = useState<ClientDto | null>(null);
  const [banTarget, setBanTarget] = useState<ClientDto | null>(null);
  const [banDuration, setBanDuration] = useState("3600");
  const [banReason, setBanReason] = useState("");
  const [removeGroupTarget, setRemoveGroupTarget] = useState<{
    databaseId: number;
    serverGroupId: number;
  } | null>(null);

  const fullClients = clients
    ?.filter((c) => c.type === ClientType.FULL_CLIENT)
    .sort((a, b) => (a.nickName ?? "").localeCompare(b.nickName ?? ""));

  const getClientIcon = (client: ClientDto) => {
    if (client.detail?.away) return <Moon className="h-4 w-4" />;
    if (client.detail?.outputMuted) return <VolumeX className="h-4 w-4" />;
    if (client.detail?.inputMuted) return <MicOff className="h-4 w-4" />;
    return <User className="h-4 w-4" />;
  };

  const handlePoke = () => {
    if (pokeTarget?.id === undefined || !pokeMessage.trim()) return;
    pokeClient.mutate(
      { id: pokeTarget.id, message: pokeMessage },
      {
        onSuccess: () => {
          setPokeTarget(null);
          setPokeMessage("");
        },
      },
    );
  };

  const handleAddGroup = () => {
    if (addGroupTarget?.databaseId === undefined || !selectedGroupId) return;
    addPermission.mutate(
      { databaseId: addGroupTarget.databaseId, serverGroupId: parseInt(selectedGroupId, 10) },
      {
        onSuccess: () => {
          setAddGroupTarget(null);
          setSelectedGroupId("");
        },
      },
    );
  };

  const handleKick = () => {
    if (kickTarget?.id === undefined) return;
    kickClient.mutate(kickTarget.id, { onSuccess: () => setKickTarget(null) });
  };

  const closeBanDialog = () => {
    setBanTarget(null);
    setBanDuration("3600");
    setBanReason("");
  };

  const banDurationSeconds = Number(banDuration);
  const isBanDurationValid =
    banDuration.trim() !== "" && Number.isInteger(banDurationSeconds) && banDurationSeconds >= 0;

  const handleBan = () => {
    if (banTarget?.id === undefined || !isBanDurationValid) return;
    banClient.mutate(
      { id: banTarget.id, duration: banDurationSeconds, reason: banReason.trim() || undefined },
      { onSuccess: closeBanDialog },
    );
  };

  const handleRemoveGroup = () => {
    if (!removeGroupTarget) return;
    removePermission.mutate(removeGroupTarget, {
      onSuccess: () => setRemoveGroupTarget(null),
    });
  };

  return (
    <div className="md:w-1/2 w-full m-auto">
      <h2 className="text-2xl font-bold m-4">Client administration</h2>
      <p className="text-lg">Connected clients</p>

      {isLoading ? (
        <div className="m-4 flex justify-center">
          <Loader2 className="h-6 w-6 animate-spin" />
        </div>
      ) : isError ? (
        <p className="m-4 text-destructive">Failed to load clients.</p>
      ) : !fullClients?.length ? (
        <div className="m-4">
          <p>No clients connected</p>
        </div>
      ) : (
        <div data-testid="clients-table">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Client</TableHead>
                <TableHead>Groups</TableHead>
                <TableHead className="w-12" />
              </TableRow>
            </TableHeader>
            <TableBody>
              {fullClients.map((client) => (
                <TableRow key={client.id}>
                  <TableCell>
                    <div className="flex items-center gap-2">
                      {getClientIcon(client)}
                      <span className="font-semibold">{client.nickName}</span>
                    </div>
                  </TableCell>
                  <TableCell>
                    <div className="flex items-center flex-wrap gap-1">
                      <ChevronsUp className="h-4 w-4 text-muted-foreground" />
                      {client.detail?.serverGroupIds?.map((groupId) => {
                        const group = serverGroups?.find((g) => g.id === groupId);
                        if (!group) return null;
                        return (
                          <Badge key={groupId} variant="secondary" className="gap-1 pr-1">
                            {group.name}
                            {group.name !== "Guest" && (
                              <button
                                type="button"
                                className="ml-0.5 rounded-full hover:text-destructive"
                                title={`Remove from ${group.name}`}
                                onClick={() =>
                                  client.databaseId !== undefined &&
                                  setRemoveGroupTarget({
                                    databaseId: client.databaseId,
                                    serverGroupId: groupId,
                                  })
                                }
                              >
                                <X className="h-3 w-3" />
                              </button>
                            )}
                          </Badge>
                        );
                      })}
                      <Button
                        variant="outline"
                        size="icon"
                        className="h-5 w-5"
                        title="Add to server group"
                        onClick={() => setAddGroupTarget(client)}
                      >
                        <Plus className="h-3 w-3" />
                      </Button>
                    </div>
                  </TableCell>
                  <TableCell>
                    <DropdownMenu>
                      <DropdownMenuTrigger asChild>
                        <Button variant="ghost" size="icon" className="h-8 w-8">
                          <MoreHorizontal className="h-4 w-4" />
                        </Button>
                      </DropdownMenuTrigger>
                      <DropdownMenuContent align="end">
                        <DropdownMenuItem onClick={() => setKickTarget(client)}>
                          <Trash2 className="mr-2 h-4 w-4" />
                          Kick
                        </DropdownMenuItem>
                        <DropdownMenuItem onClick={() => setBanTarget(client)}>
                          <MinusCircle className="mr-2 h-4 w-4" />
                          Ban
                        </DropdownMenuItem>
                        <DropdownMenuItem onClick={() => setPokeTarget(client)}>
                          <MessageSquare className="mr-2 h-4 w-4" />
                          Poke
                        </DropdownMenuItem>
                      </DropdownMenuContent>
                    </DropdownMenu>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <Dialog
        open={pokeTarget !== null}
        onOpenChange={(open) => {
          if (!open) {
            setPokeTarget(null);
            setPokeMessage("");
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Poke client</DialogTitle>
          </DialogHeader>
          <p className="text-sm text-muted-foreground">Send a message via a Poke</p>
          <Input
            placeholder="Message"
            maxLength={100}
            value={pokeMessage}
            onChange={(e) => setPokeMessage(e.target.value)}
          />
          <DialogFooter>
            <Button
              variant="outline"
              onClick={() => {
                setPokeTarget(null);
                setPokeMessage("");
              }}
            >
              Cancel
            </Button>
            <Button onClick={handlePoke} disabled={!pokeMessage.trim() || pokeClient.isPending}>
              {pokeClient.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              Send
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog
        open={addGroupTarget !== null}
        onOpenChange={(open) => {
          if (!open) {
            setAddGroupTarget(null);
            setSelectedGroupId("");
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Add server group</DialogTitle>
          </DialogHeader>
          <p className="text-sm text-muted-foreground">Add client to server group</p>
          <Select value={selectedGroupId} onValueChange={setSelectedGroupId}>
            <SelectTrigger>
              <SelectValue placeholder="Select group" />
            </SelectTrigger>
            <SelectContent>
              {serverGroups?.map((group) => (
                <SelectItem key={group.id} value={String(group.id)}>
                  {group.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          <DialogFooter>
            <Button
              variant="outline"
              onClick={() => {
                setAddGroupTarget(null);
                setSelectedGroupId("");
              }}
            >
              Cancel
            </Button>
            <Button onClick={handleAddGroup} disabled={!selectedGroupId || addPermission.isPending}>
              {addPermission.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              Add
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={kickTarget !== null} onOpenChange={(open) => !open && setKickTarget(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Kick client</DialogTitle>
          </DialogHeader>
          <p className="text-sm text-muted-foreground">
            Kick <span className="font-semibold">{kickTarget?.nickName}</span> from the server?
          </p>
          <DialogFooter>
            <Button variant="outline" onClick={() => setKickTarget(null)}>
              Cancel
            </Button>
            <Button variant="destructive" onClick={handleKick} disabled={kickClient.isPending}>
              {kickClient.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              Kick
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={banTarget !== null} onOpenChange={(open) => !open && closeBanDialog()}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Ban {banTarget?.nickName}</DialogTitle>
          </DialogHeader>
          <div className="space-y-2">
            <Label htmlFor="ban-duration">Duration in seconds (0 bans permanently)</Label>
            <Input
              id="ban-duration"
              type="number"
              min={0}
              value={banDuration}
              onChange={(e) => setBanDuration(e.target.value)}
            />
            <Label htmlFor="ban-reason">Reason</Label>
            <Input id="ban-reason" maxLength={255} value={banReason} onChange={(e) => setBanReason(e.target.value)} />
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={closeBanDialog}>
              Cancel
            </Button>
            <Button variant="destructive" onClick={handleBan} disabled={!isBanDurationValid || banClient.isPending}>
              {banClient.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              Ban
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      <Dialog open={removeGroupTarget !== null} onOpenChange={(open) => !open && setRemoveGroupTarget(null)}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Remove from group</DialogTitle>
          </DialogHeader>
          <p className="text-sm text-muted-foreground">
            Are you sure you want to remove this client from the server group?
          </p>
          <DialogFooter>
            <Button variant="outline" onClick={() => setRemoveGroupTarget(null)}>
              Cancel
            </Button>
            <Button variant="destructive" onClick={handleRemoveGroup} disabled={removePermission.isPending}>
              {removePermission.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
};
