import { useTranslation } from "react-i18next";
import type { TransferStatus } from "../api/types";
import { Badge } from "./ui/feedback";

export function StatusBadge({ status }: { status: TransferStatus }) {
  const { t } = useTranslation();
  const tone = status === "Completed" ? "success" : status === "Rejected" ? "danger" : "neutral";
  return <Badge tone={tone}>{t(`transfers.statusValue.${status}`)}</Badge>;
}
