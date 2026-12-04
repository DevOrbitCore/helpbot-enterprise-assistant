export type UserRole = "hod" | "professor" | "student";

export interface AuthenticatedUser {
  id: number;
  username: string;
  email: string;
  role: UserRole;
  full_name: string;
  department_id: number | null;
  department_name: string | null;
  department_code: string | null;
  is_active: boolean;
}

export interface LoginResponse {
  access_token: string;
  token_type: string;
  user: AuthenticatedUser;
}

export interface Department {
  id: number;
  code: string;
  name: string;
}

export interface NotificationItem {
  id: string;
  severity: "info" | "warning" | "danger" | "success";
  title: string;
  detail: string;
  route: string;
}

export interface DashboardSummary {
  role: UserRole;
  profile_status?: string;
  metrics: Record<string, number>;
}

export interface UserListItem {
  id: number;
  username: string;
  email: string;
  role: UserRole;
  full_name: string;
  department_id: number | null;
  department_name: string | null;
  is_active: boolean;
  member_code?: string;
  profile_status?: string;
  created_at?: string;
}

export interface ProfileHistoryItem {
  id: number;
  action: string;
  actor_name: string | null;
  reason: string;
  created_at: string;
}

export interface ProfileRecord {
  id?: number;
  user_id: number;
  profile_type: UserRole;
  username: string;
  email: string;
  full_name: string;
  role: UserRole;
  department_name: string | null;
  status: string;
  is_editable: boolean;
  rejection_reason?: string;
  student_code?: string;
  professor_code?: string;
  photo_url?: string;
  phone?: string;
  address?: string;
  program?: string;
  academic_year?: string;
  guardian_contact?: string;
  office_location?: string;
  designation?: string;
  qualification?: string;
  specialization?: string;
  bio?: string;
  assigned_courses?: Array<{ id: number; code: string; name: string; status: string }>;
  history?: ProfileHistoryItem[];
}

export interface CourseItem {
  id: number;
  code: string;
  name: string;
  description: string;
  department_id: number | null;
  department_name: string | null;
  professor_id: number;
  professor_name: string;
  academic_year: string;
  duration: string;
  learning_material: string;
  status: "Draft" | "Published" | "Archived";
  is_registered?: boolean;
  registration_status?: string;
  progress_percent?: number;
  enrolled_count?: number;
  activity_count?: number;
  registration?: { status: string; progress_percent: number } | null;
  activities?: CourseActivityItem[];
  enrolled_students?: Array<Record<string, unknown>>;
}

export interface ActivitySubmissionItem {
  id: number;
  activity_id: number;
  student_id: number;
  student_name?: string;
  student_code?: string;
  answers: string[];
  status: "Submitted" | "Graded";
  marks_awarded: number | null;
  feedback: string;
  submitted_at: string;
}

export interface CourseActivityItem {
  id: number;
  course_id: number;
  title: string;
  instructions: string;
  questions: string[];
  max_marks: number;
  deadline: string;
  is_published: boolean;
  my_submission?: ActivitySubmissionItem | null;
  submissions?: ActivitySubmissionItem[];
}

export interface LibraryBookItem {
  id: number;
  title: string;
  description: string;
  subject: string;
  department_id: number | null;
  file_name: string;
  file_size_bytes: number;
  mime_type: string;
  uploaded_by: number;
  uploaded_by_name?: string;
  created_at: string;
}

export interface FeeAssignmentItem {
  id: number;
  student_id: number;
  student_name?: string;
  student_code?: string;
  title: string;
  description: string;
  amount: number;
  paid_amount: number;
  balance_due: number;
  due_date: string;
  status: "Pending" | "Partial" | "Paid";
}

export interface PaymentTransactionItem {
  id: number;
  receipt_number: string;
  fee_assignment_id: number;
  fee_title?: string;
  student_name?: string;
  amount: number;
  status: "Success" | "Failed";
  payment_method_label: string;
  is_simulated: boolean;
  created_at: string;
}

export interface FeesDashboardResponse {
  summary: {
    total_assigned: number;
    total_paid: number;
    pending_count: number;
    outstanding_balance: number;
  };
  fees: FeeAssignmentItem[];
  transactions: PaymentTransactionItem[];
}

export interface ExamQuestionItem {
  id: number;
  order_index: number;
  question_type: "mcq" | "true_false" | "short_answer";
  prompt: string;
  options: string[];
  correct_answer?: string;
  marks: number;
}

export interface ExamAnswerItem {
  id: number;
  attempt_id: number;
  question_id: number;
  answer_text: string;
  is_correct: boolean | null;
  marks_awarded: number | null;
  feedback: string;
}

export interface ExamAttemptItem {
  id: number;
  exam_id: number;
  student_id: number;
  student_name?: string;
  student_code?: string;
  status: "InProgress" | "Submitted" | "Evaluated";
  started_at: string;
  submitted_at: string | null;
  objective_score: number | null;
  subjective_score: number | null;
  total_score: number | null;
  max_score: number;
  answers?: ExamAnswerItem[];
}

export interface ExamItem {
  id: number;
  course_id: number;
  course_code: string;
  course_name: string;
  professor_name: string;
  title: string;
  description: string;
  instructions: string;
  duration_minutes: number;
  start_at: string;
  end_at: string;
  is_published: boolean;
  results_published: boolean;
  question_count?: number;
  attempt_count?: number;
  attempt_status?: string | null;
  total_score?: number | null;
  max_score?: number | null;
  questions?: ExamQuestionItem[];
  assigned_student_ids?: number[];
  my_attempt?: ExamAttemptItem | null;
  attempts?: ExamAttemptItem[];
}
