import { LibraryFormView } from "@/features/library/LibraryFormView";
export default async function LibraryEditPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <LibraryFormView bookId={Number(id)} />;
}
