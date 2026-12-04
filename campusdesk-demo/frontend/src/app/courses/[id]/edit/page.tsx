import { CourseFormView } from "@/features/courses/CourseFormView";
export default async function CourseEditPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <CourseFormView courseId={Number(id)} />;
}
