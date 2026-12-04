import { UserFormView } from "@/features/users/UserFormView";
export default async function UserEditPage({ params }: { params: Promise<{ id: string }> }) {
  const { id } = await params;
  return <UserFormView userId={Number(id)} />;
}
