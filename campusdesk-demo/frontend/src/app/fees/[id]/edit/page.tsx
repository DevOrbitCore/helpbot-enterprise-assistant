import { FeeFormView } from "@/features/fees/FeeFormView";
export default async function FeeEditPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <FeeFormView feeId={Number(id)} />;
}
