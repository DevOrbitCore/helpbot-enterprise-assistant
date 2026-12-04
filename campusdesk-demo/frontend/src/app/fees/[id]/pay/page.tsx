import { DemoPaymentView } from "@/features/fees/DemoPaymentView";
export default async function DemoPaymentPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <DemoPaymentView feeId={Number(id)} />;
}
