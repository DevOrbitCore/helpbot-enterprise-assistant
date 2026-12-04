import { ExamEvaluateView } from "@/features/exams/ExamEvaluateView";
export default async function ExamEvaluatePage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <ExamEvaluateView examId={Number(id)} />;
}
