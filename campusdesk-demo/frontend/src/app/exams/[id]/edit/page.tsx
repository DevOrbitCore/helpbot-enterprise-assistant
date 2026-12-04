import { ExamFormView } from "@/features/exams/ExamFormView";
export default async function ExamEditPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <ExamFormView examId={Number(id)} />;
}
