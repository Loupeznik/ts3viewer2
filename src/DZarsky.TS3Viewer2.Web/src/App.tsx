import { lazy, Suspense } from "react";
import { Route, Routes } from "react-router";
import { Loader } from "@/components/Loader";
import { Navbar } from "@/components/navigation/Navbar";
import { RequirePermission } from "@/components/RequirePermission";
import { Toaster } from "@/components/ui/sonner";
import { pagePermissions } from "@/lib/permissions";
import { AudioBotPage } from "./pages/AudioBot";
import { ConnectPage } from "./pages/Connect";
import { MainPage } from "./pages/Main";
import { StatusPage } from "./pages/Status";
import { UploadPage } from "./pages/Upload";

const AdminPage = lazy(() => import("./pages/Admin").then((module) => ({ default: module.AdminPage })));
const AdminMainPage = lazy(() => import("./pages/admin/Main").then((module) => ({ default: module.AdminMainPage })));
const ChannelsPage = lazy(() => import("./pages/admin/Channels").then((module) => ({ default: module.ChannelsPage })));
const ClientsPage = lazy(() => import("./pages/admin/Clients").then((module) => ({ default: module.ClientsPage })));
const FilesPage = lazy(() => import("./pages/admin/Files").then((module) => ({ default: module.FilesPage })));
const ServerPage = lazy(() => import("./pages/admin/Server").then((module) => ({ default: module.ServerPage })));
const UsersPage = lazy(() => import("./pages/admin/Users").then((module) => ({ default: module.UsersPage })));

function App() {
  return (
    <div className="h-screen bg-background">
      <Navbar />
      <Suspense fallback={<Loader />}>
        <Routes>
          <Route path="/" element={<MainPage />} />
          <Route path="/status" element={<StatusPage />} />
          <Route path="/connect" element={<ConnectPage />} />
          <Route path="/upload" element={<UploadPage />} />
          <Route path="/bot" element={<AudioBotPage />} />
          <Route path="/admin" element={<AdminPage />}>
            <Route index element={<AdminMainPage />} />
            <Route
              path="channels"
              element={
                <RequirePermission permissions={pagePermissions.channels}>
                  <ChannelsPage />
                </RequirePermission>
              }
            />
            <Route
              path="clients"
              element={
                <RequirePermission permissions={pagePermissions.clients}>
                  <ClientsPage />
                </RequirePermission>
              }
            />
            <Route
              path="files"
              element={
                <RequirePermission permissions={pagePermissions.files}>
                  <FilesPage />
                </RequirePermission>
              }
            />
            <Route
              path="server"
              element={
                <RequirePermission permissions={pagePermissions.server}>
                  <ServerPage />
                </RequirePermission>
              }
            />
            <Route
              path="users"
              element={
                <RequirePermission permissions={pagePermissions.users}>
                  <UsersPage />
                </RequirePermission>
              }
            />
          </Route>
        </Routes>
      </Suspense>
      <Toaster />
    </div>
  );
}

export default App;
