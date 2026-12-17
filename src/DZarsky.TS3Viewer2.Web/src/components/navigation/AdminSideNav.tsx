import { File, LogOut, type LucideIcon, Phone, Server, User, UserCheck, Users } from "lucide-react";
import { Link, useLocation } from "react-router";
import { Button } from "@/components/ui/button";
import { Separator } from "@/components/ui/separator";
import { type CurrentUser, hasAnyPermission } from "@/lib/auth";
import { pagePermissions } from "@/lib/permissions";

type NavItem = {
  path: string;
  label: string;
  icon: LucideIcon;
  permissions: readonly string[];
};

const navItems: NavItem[] = [
  { path: "/admin/files", label: "Files", icon: File, permissions: pagePermissions.files },
  { path: "/admin/clients", label: "Clients", icon: Users, permissions: pagePermissions.clients },
  { path: "/admin/channels", label: "Channels", icon: Phone, permissions: pagePermissions.channels },
  { path: "/admin/server", label: "Server", icon: Server, permissions: pagePermissions.server },
  { path: "/admin/users", label: "API users", icon: UserCheck, permissions: pagePermissions.users },
];

type AdminSideNavProps = {
  user: CurrentUser;
  onLogout: () => void;
};

export const AdminSideNav = ({ user, onLogout }: AdminSideNavProps) => {
  const { pathname } = useLocation();

  return (
    <div className="flex flex-col p-3 bg-gray-900 text-gray-100 rounded max-w-screen">
      <ul className="pt-2 pb-4 space-y-1 text-sm">
        {navItems
          .filter((item) => hasAnyPermission(user, item.permissions))
          .map(({ path, label, icon: Icon }) => (
            <li key={path}>
              <Button
                variant="ghost"
                asChild
                className={`w-full justify-start gap-3 ${pathname === path ? "bg-gray-700 text-white" : "text-gray-300 hover:bg-gray-700 hover:text-white"}`}
              >
                <Link to={path}>
                  <Icon className="w-5 h-5" />
                  <span className="font-semibold">{label}</span>
                </Link>
              </Button>
            </li>
          ))}
      </ul>
      <Separator className="my-2 bg-gray-700" />
      <div className="flex items-center py-2 mt-4 justify-between rounded-lg bg-gray-800 px-3">
        <div className="flex md:flex-row flex-col md:items-center gap-2 md:gap-3 min-w-0">
          <User className="w-6 h-6 text-gray-300 shrink-0" />
          <h2 data-testid="current-user" className="text-sm md:text-base font-semibold truncate">
            {user.username}
          </h2>
        </div>
        <Button
          variant="ghost"
          size="sm"
          className="text-gray-300 hover:text-red-400 hover:bg-transparent flex flex-col items-center gap-1"
          onClick={onLogout}
        >
          <LogOut className="w-5 h-5" />
          <span className="text-xs">Logout</span>
        </Button>
      </div>
    </div>
  );
};
