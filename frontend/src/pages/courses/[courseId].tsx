import { useEffect, useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/router';
import {
  AcademicCapIcon,
  ArrowLeftIcon,
  CalendarIcon,
  ClockIcon,
  CurrencyDollarIcon,
  MapPinIcon,
  UserGroupIcon,
} from '@heroicons/react/24/outline';
import Layout from '@/components/Layout';
import apiClient from '@/lib/api-client';
import { useTenantPath } from '@/lib/tenant-path';

interface CourseInstructor {
  id: string;
  firstName: string;
  lastName: string;
  email?: string;
  phone?: string;
  isPrimary: boolean;
}

interface CourseDetails {
  id: string;
  name: string;
  code?: string;
  description?: string;
  room?: { id: string; name: string; capacity: number };
  maxCapacity: number;
  currentEnrollment: number;
  availableSpots: number;
  isFull: boolean;
  fee: number;
  periodCode?: string;
  startTime?: string;
  endTime?: string;
  ageGroup: string;
  semester?: { id: string; name: string };
  instructors?: CourseInstructor[];
  instructorNames?: string[];
}

const formatCurrency = (amount: number) =>
  new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(amount);

const formatTime = (value?: string) => {
  if (!value) {
    return null;
  }

  const [hours, minutes] = value.split(':').map(Number);
  if (Number.isNaN(hours) || Number.isNaN(minutes)) {
    return null;
  }

  const date = new Date();
  date.setHours(hours, minutes, 0, 0);
  return date.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' });
};

export default function CourseDetailsPage() {
  const router = useRouter();
  const tenantPath = useTenantPath();
  const [course, setCourse] = useState<CourseDetails | null>(null);
  const [loading, setLoading] = useState(true);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const courseId = typeof router.query.courseId === 'string' ? router.query.courseId : null;

  useEffect(() => {
    if (!router.isReady || !courseId) {
      return;
    }

    let cancelled = false;

    const loadCourse = async () => {
      setLoading(true);
      setError(null);
      setNotFound(false);

      try {
        const response = await apiClient.get(`/api/courses/${courseId}`);
        if (cancelled) {
          return;
        }

        if (response.status === 404 || response.status === 400) {
          setNotFound(true);
        } else if (!response.ok) {
          setError('Failed to load course details.');
        } else {
          setCourse(await response.json());
        }
      } catch {
        if (!cancelled) {
          setError('Failed to load course details.');
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    };

    void loadCourse();

    return () => {
      cancelled = true;
    };
  }, [router.isReady, courseId]);

  const backLink = (
    <Link
      href={tenantPath('/courses')}
      data-testid="back-to-courses"
      className="inline-flex items-center text-sm text-gray-600 hover:text-gray-900 mb-6"
    >
      <ArrowLeftIcon className="h-4 w-4 mr-1" />
      Back to Courses
    </Link>
  );

  if (loading) {
    return (
      <Layout>
        <div className="max-w-4xl mx-auto py-8 px-4" data-testid="course-details-loading">
          <div className="flex items-center justify-center h-64">
            <div className="animate-spin rounded-full h-12 w-12 border-b-2 border-primary-600"></div>
          </div>
        </div>
      </Layout>
    );
  }

  if (notFound || error || !course) {
    return (
      <Layout>
        <div className="max-w-4xl mx-auto py-8 px-4">
          {backLink}
          <div className="bg-white rounded-lg shadow p-8 text-center" data-testid="course-details-error">
            <h1 className="text-xl font-semibold text-gray-900">
              {notFound ? 'Course not found' : 'Unable to load course'}
            </h1>
            <p className="mt-2 text-sm text-gray-600">
              {notFound ? 'This course may have been removed or the link is incorrect.' : error}
            </p>
          </div>
        </div>
      </Layout>
    );
  }

  const startTime = formatTime(course.startTime);
  const endTime = formatTime(course.endTime);
  const schedule = [course.periodCode, startTime && endTime ? `${startTime} – ${endTime}` : startTime]
    .filter(Boolean)
    .join(' · ');
  const instructors = course.instructors ?? [];
  const percentFull = course.maxCapacity > 0
    ? Math.min(Math.round((course.currentEnrollment / course.maxCapacity) * 100), 100)
    : 0;

  return (
    <Layout>
      <div className="max-w-4xl mx-auto py-8 px-4" data-testid="course-details-page">
        {backLink}

        <div className="bg-white rounded-lg shadow">
          <div className="p-6 border-b border-gray-200">
            <div className="flex items-start justify-between">
              <div className="min-w-0">
                <h1 className="text-2xl font-bold text-gray-900" data-testid="course-details-name">
                  {course.name}
                </h1>
                {course.code && (
                  <p className="mt-1 text-sm text-gray-600 font-mono" data-testid="course-details-code">
                    {course.code}
                  </p>
                )}
              </div>
              <span className="ml-4 inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-blue-100 text-blue-800">
                {course.ageGroup}
              </span>
            </div>
            {course.description && (
              <p className="mt-4 text-gray-700 whitespace-pre-line" data-testid="course-details-description">
                {course.description}
              </p>
            )}
          </div>

          <div className="p-6 grid grid-cols-1 md:grid-cols-2 gap-4">
            {course.semester && (
              <div className="flex items-center text-sm text-gray-700">
                <CalendarIcon className="h-5 w-5 mr-3 text-gray-400" />
                <span data-testid="course-details-semester">{course.semester.name}</span>
              </div>
            )}
            {schedule && (
              <div className="flex items-center text-sm text-gray-700">
                <ClockIcon className="h-5 w-5 mr-3 text-gray-400" />
                <span data-testid="course-details-schedule">{schedule}</span>
              </div>
            )}
            {course.room && (
              <div className="flex items-center text-sm text-gray-700">
                <MapPinIcon className="h-5 w-5 mr-3 text-gray-400" />
                <span data-testid="course-details-room">{course.room.name} (Capacity: {course.room.capacity})</span>
              </div>
            )}
            <div className="flex items-center text-sm text-gray-700">
              <CurrencyDollarIcon className="h-5 w-5 mr-3 text-gray-400" />
              <span data-testid="course-details-fee">{course.fee > 0 ? formatCurrency(course.fee) : 'Free'}</span>
            </div>
          </div>

          <div className="px-6 pb-6">
            <div className="flex items-center justify-between text-sm text-gray-700 mb-1">
              <span className="flex items-center">
                <UserGroupIcon className="h-5 w-5 mr-3 text-gray-400" />
                <span data-testid="course-details-enrollment">
                  {course.currentEnrollment} / {course.maxCapacity} students
                  {course.isFull ? ' (Full)' : ''}
                </span>
              </span>
              <span>{percentFull}%</span>
            </div>
            <div className="w-full bg-gray-200 rounded-full h-2">
              <div
                className={`h-2 rounded-full ${
                  course.isFull ? 'bg-red-500' : percentFull >= 80 ? 'bg-yellow-500' : 'bg-green-500'
                }`}
                style={{ width: `${percentFull}%` }}
              ></div>
            </div>
          </div>

          <div className="px-6 pb-6 border-t border-gray-200 pt-6" data-testid="course-details-instructors">
            <h2 className="flex items-center text-lg font-semibold text-gray-900 mb-3">
              <AcademicCapIcon className="h-5 w-5 mr-2 text-gray-400" />
              Instructor{instructors.length > 1 ? 's' : ''}
            </h2>
            {instructors.length > 0 ? (
              <ul className="space-y-2">
                {instructors.map((instructor) => (
                  <li key={instructor.id} className="text-sm text-gray-700">
                    <span className="font-medium">{instructor.firstName} {instructor.lastName}</span>
                    {instructor.isPrimary && (
                      <span className="ml-2 inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-green-100 text-green-800">
                        Primary
                      </span>
                    )}
                  </li>
                ))}
              </ul>
            ) : course.instructorNames && course.instructorNames.length > 0 ? (
              <p className="text-sm text-gray-700">{course.instructorNames.join(', ')}</p>
            ) : (
              <p className="text-sm text-gray-500">No instructors assigned yet.</p>
            )}
          </div>
        </div>
      </div>
    </Layout>
  );
}
