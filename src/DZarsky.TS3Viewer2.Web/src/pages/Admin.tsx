import { useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { Outlet } from "react-router";
import { Card, CardContent } from "@/components/ui/card";
import { type CurrentUser, getCurrentUser, sessionExpiredEvent, signOut } from "@/lib/auth";
import { Login } from "../components/Login";
import { AdminSideNav } from "../components/navigation/AdminSideNav";

export type AdminOutletContext = {
  user: CurrentUser;
};

export const AdminPage = () => {
  const queryClient = useQueryClient();
  const [user, setUser] = useState<CurrentUser | null>(getCurrentUser);

  useEffect(() => {
    const onSessionExpired = () => {
      queryClient.clear();
      setUser(null);
    };

    window.addEventListener(sessionExpiredEvent, onSessionExpired);
    return () => window.removeEventListener(sessionExpiredEvent, onSessionExpired);
  }, [queryClient]);

  const onLogout = () => {
    signOut();
    queryClient.clear();
    setUser(null);
  };

  if (!user) {
    return <Login onLogin={() => setUser(getCurrentUser())} />;
  }

  return (
    <div data-testid="admin-layout" className="p-4 w-full sm:p-8 bg-background">
      <h1 className="mb-2 text-3xl font-bold text-center text-foreground">Administration</h1>
      <Card className="mt-3">
        <CardContent className="flex md:flex-row flex-col px-4 py-2.5 text-foreground">
          <AdminSideNav user={user} onLogout={onLogout} />
          <div className="mx-auto w-full md:w-screen">
            <Outlet context={{ user } satisfies AdminOutletContext} />
          </div>
        </CardContent>
      </Card>
    </div>
  );
};
