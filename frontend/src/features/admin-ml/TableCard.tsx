import type { ReactNode } from "react";
import { Card } from "../../app/ui";

// A titled card holding a scrollable admin table; children are the <thead> and <tbody>.
export function TableCard({
  title,
  children,
}: {
  title: string;
  children: ReactNode;
}) {
  return (
    <Card className="listings-card">
      <h2 className="admin-ml__section-title">{title}</h2>
      <div className="admin-ml__table-wrap">
        <table className="admin-ml__table">{children}</table>
      </div>
    </Card>
  );
}
