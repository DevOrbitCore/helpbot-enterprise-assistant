import { ExamAttemptView } from "@/features/exams/ExamAttemptView";
export default async function ExamAttemptPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <ExamAttemptView examId={Number(id)} />;
}
