import type { ReactNode } from "react";
import { useOutletContext } from "react-router";
import { hasAnyPermission } from "@/lib/auth";
import type { AdminOutletContext } from "@/pages/Admin";

type RequirePermissionProps = {
  permissions: readonly string[];
  children: ReactNode;
};

export const RequirePermission = ({ permissions, children }: RequirePermissionProps) => {
  const { user } = useOutletContext<AdminOutletContext>();

  if (!hasAnyPermission(user, permissions)) {
    return (
      <p data-testid="permission-denied" className="m-8 text-center text-muted-foreground">
        You do not have permission to view this page.
      </p>
    );
  }

  return children;
};
