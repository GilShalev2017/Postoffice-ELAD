import { createBrowserRouter, Navigate, RouterProvider } from "react-router";
import { RequireAuth } from "./auth/RequireAuth";
import { Layout } from "./components/Layout";
import { AccountHistoryPage } from "./pages/AccountHistoryPage";
import { DashboardPage } from "./pages/DashboardPage";
import { LandingPage } from "./pages/LandingPage";
import { NewTransferPage } from "./pages/NewTransferPage";
import { TransferDetailsPage } from "./pages/TransferDetailsPage";
import { TransfersPage } from "./pages/TransfersPage";

const router = createBrowserRouter([
  { path: "/", element: <LandingPage /> },
  {
    element: (
      <RequireAuth>
        <Layout />
      </RequireAuth>
    ),
    children: [
      { path: "/accounts", element: <DashboardPage /> },
      { path: "/accounts/:id", element: <AccountHistoryPage /> },
      { path: "/transfers", element: <TransfersPage /> },
      { path: "/transfers/new", element: <NewTransferPage /> },
      { path: "/transfers/:id", element: <TransferDetailsPage /> },
    ],
  },
  { path: "*", element: <Navigate to="/" replace /> },
]);

export function App() {
  return <RouterProvider router={router} />;
}
