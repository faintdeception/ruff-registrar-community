import { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/router';
import { useAuth } from '@/lib/auth';
import { useTenantPath } from '@/lib/tenant-path';
import Layout from '@/components/Layout';
import apiClient from '@/lib/api-client';
import {
  BookOpenIcon,
  CalendarIcon,
  UserGroupIcon,
  PlusIcon,
  AcademicCapIcon,
  ClockIcon,
  MapPinIcon,
  CurrencyDollarIcon,
  CreditCardIcon,
  XMarkIcon
} from '@heroicons/react/24/outline';

interface Semester {
  id: string;
  name: string;
  code: string;
  startDate: string;
  endDate: string;
  registrationStartDate: string;
  registrationEndDate: string;
  isActive: boolean;
  courseCount: number;
}

interface Course {
  id: string;
  name: string;
  code: string;
  description: string;
  roomId?: string;
  room?: {
    id: string;
    name: string;
    capacity: number;
    roomType: number;
  };
  maxCapacity: number;
  currentEnrollment: number;
  fee: number;
  periodCode: string;
  ageGroup: string;
  instructorNames?: string[]; // Made optional since courses can be created without instructors
  instructors?: CourseInstructor[]; // Full instructor objects with IDs
  semesterName: string;
  createdAt: string;
  updatedAt: string;
}

interface Room {
  id: string;
  name: string;
  capacity: number;
  notes?: string;
  roomType: number;
  createdAt: string;
  updatedAt: string;
}

interface CourseInstructor {
  id: string;
  courseId: string;
  accountHolderId?: string;
  firstName: string;
  lastName: string;
  email?: string;
  phone?: string;
  isPrimary: boolean;
  accountHolder?: {
    id: string;
    firstName: string;
    lastName: string;
    emailAddress: string;
  };
}

interface AccountHolder {
  id: string;
  firstName: string;
  lastName: string;
  emailAddress: string;
  students?: Student[];
}

interface Student {
  id: string;
  firstName: string;
  lastName: string;
  enrollments?: Enrollment[];
}

interface Enrollment {
  id: string;
  courseId: string;
  enrollmentType: string;
  paymentStatus: string;
}

interface TenantPaymentConnectStatus {
  isAvailable: boolean;
  isConnected: boolean;
  detailsSubmitted: boolean;
  chargesEnabled: boolean;
  payoutsEnabled: boolean;
  unavailableReason?: string | null;
}

interface CreateCourseInstructorPayload {
  courseId: string;
  accountHolderId: string | null;
  firstName: string;
  lastName: string;
  email: string | null;
  phone: string | null;
  isPrimary: boolean;
}

export default function CoursesPage() {
  const router = useRouter();
  const tenantPath = useTenantPath();
  const { user } = useAuth();
  const [semesters, setSemesters] = useState<Semester[]>([]);
  const [courses, setCourses] = useState<Course[]>([]);
  const [selectedSemester, setSelectedSemester] = useState<string>('');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [activeSemester, setActiveSemester] = useState<Semester | null>(null);
  const [showCreateModal, setShowCreateModal] = useState(false);
  const [showEditModal, setShowEditModal] = useState(false);
  const [editingCourse, setEditingCourse] = useState<Course | null>(null);
  const [availableMembers, setAvailableMembers] = useState<AccountHolder[]>([]);
  const [availableRooms, setAvailableRooms] = useState<Room[]>([]);
  const [accountHolder, setAccountHolder] = useState<AccountHolder | null>(null);
  const [connectStatus, setConnectStatus] = useState<TenantPaymentConnectStatus | null>(null);
  const [connectStatusLoading, setConnectStatusLoading] = useState(false);
  const [hasLoadedConnectStatus, setHasLoadedConnectStatus] = useState(false);
  const [roomError, setRoomError] = useState<string | null>(null);
  const [isCreating, setIsCreating] = useState(false);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);
  const [showSignupModal, setShowSignupModal] = useState(false);
  const [signupCourse, setSignupCourse] = useState<Course | null>(null);
  const [selectedStudentId, setSelectedStudentId] = useState('');
  const [isSigningUp, setIsSigningUp] = useState(false);

  const isAdmin = !!user?.roles.includes('Administrator');
  const canCreateCourses = isAdmin || !!user?.roles.includes('Educator');
  const canSignUpForCourses = !!user;

  useEffect(() => {
    fetchSemesters();
    fetchAvailableRooms(); // Load rooms once when component mounts
  }, []);

  useEffect(() => {
    if (user) {
      void fetchMyAccountHolder();
      setHasLoadedConnectStatus(false);
      void fetchConnectStatus();
    } else {
      setAccountHolder(null);
      setConnectStatus(null);
      setHasLoadedConnectStatus(false);
    }
  }, [user]);

  useEffect(() => {
    if (selectedSemester) {
      fetchCoursesBySemester(selectedSemester);
    } else if (activeSemester) {
      fetchCoursesBySemester(activeSemester.id);
    }
  }, [selectedSemester, activeSemester]);

  useEffect(() => {
    if (!router.isReady) {
      return;
    }

    const checkout = typeof router.query.checkout === 'string' ? router.query.checkout : null;
    if (!checkout) {
      return;
    }

    if (checkout === 'success') {
      setSuccessMessage('Stripe checkout completed. Payment confirmation may take a moment to appear.');
    } else if (checkout === 'cancel') {
      setError('Stripe checkout was cancelled. You can reopen the course and complete payment when ready.');
    }

    void fetchMyAccountHolder();
    if (selectedSemester) {
      void fetchCoursesBySemester(selectedSemester);
    }

    void router.replace(tenantPath('/courses'), undefined, { shallow: true });
  }, [router, selectedSemester, tenantPath]);

  const fetchSemesters = async () => {
    try {
      setLoading(true);

      const semestersResponse = await apiClient.get('/api/semesters');
      
      if (!semestersResponse.ok) {
        throw new Error('Failed to fetch semesters');
      }

      const semestersData = await semestersResponse.json();
      setSemesters(semestersData);
      
      // Try to get the active semester
      try {
        const activeSemesterResponse = await apiClient.get('/api/semesters/active');

        if (activeSemesterResponse.ok) {
          const activeSemesterData = await activeSemesterResponse.json();
          setActiveSemester(activeSemesterData);
          if (!selectedSemester && activeSemesterData) {
            setSelectedSemester(activeSemesterData.id);
          }
        } else {
          // No active semester found, use the first one if available
          if (semestersData.length > 0) {
            setSelectedSemester(semestersData[0].id);
          }
        }
      } catch {
        // No active semester found, use the first one if available
        if (semestersData.length > 0) {
          setSelectedSemester(semestersData[0].id);
        }
      }
    } catch (err) {
      setError('Failed to fetch semesters');
      console.error('Error fetching semesters:', err);
    } finally {
      setLoading(false);
    }
  };

  const fetchCoursesBySemester = async (semesterId: string) => {
    try {
      const coursesResponse = await apiClient.get(`/api/courses/semester/${semesterId}`);

      if (!coursesResponse.ok) {
        throw new Error('Failed to fetch courses');
      }

      const coursesData = await coursesResponse.json();
      setCourses(coursesData);
    } catch (err) {
      setError('Failed to fetch courses');
      console.error('Error fetching courses:', err);
    }
  };

    const fetchAvailableMembers = useCallback(async () => {
    try {
      const response = await apiClient.get('/api/courses/available-members');

      if (!response.ok) {
        throw new Error('Failed to fetch available members');
      }

      const members = await response.json();
      setAvailableMembers(members);
    } catch (err) {
      console.error('Error fetching available members:', err);
    }
  }, []);

  const fetchAvailableRooms = useCallback(async () => {
    try {
      const response = await apiClient.get('/api/rooms');

      if (!response.ok) {
        let errorMessage = 'Failed to fetch rooms';
        try {
          const errorData = await response.json();
          if (errorData.message) {
            errorMessage += ': ' + errorData.message;
          }
        } catch {
          errorMessage += ` (HTTP ${response.status})`;
        }
        throw new Error(errorMessage);
      }

      const rooms = await response.json();
      setAvailableRooms(rooms);
      // Only clear error if there was one - avoid unnecessary state updates
      setRoomError(prevError => prevError ? null : prevError);
    } catch (err) {
      console.error('Error fetching rooms:', err);
      setRoomError(err instanceof Error ? err.message : 'Failed to fetch rooms');
    }
  }, []);

  const fetchMyAccountHolder = async () => {
    try {
      const response = await apiClient.get('/api/AccountHolders/me');

      if (response.ok) {
        const data = await response.json();
        setAccountHolder(data);
      }
    } catch (err) {
      console.error('Error fetching account holder:', err);
    }
  };

  const fetchConnectStatus = async () => {
    try {
      setConnectStatusLoading(true);

      const response = await apiClient.get('/api/tenant-payment-connect/status');
      if (!response.ok) {
        throw new Error('Failed to fetch tenant payment connect status');
      }

      const data = await response.json() as TenantPaymentConnectStatus;
      setConnectStatus(data);
    } catch (err) {
      console.error('Error fetching tenant payment connect status:', err);
      setConnectStatus(null);
    } finally {
      setHasLoadedConnectStatus(true);
      setConnectStatusLoading(false);
    }
  };

  const openEditModal = useCallback(async (course: Course) => {
    if (!isAdmin) return; // guard for non-admin users
    setEditingCourse(course);
    setShowEditModal(true);
    await fetchAvailableMembers();
  }, [fetchAvailableMembers, isAdmin]);

  const formatDate = (dateString: string) => {
    return new Date(dateString).toLocaleDateString('en-US', {
      year: 'numeric',
      month: 'short',
      day: 'numeric'
    });
  };

  const formatCurrency = (amount: number) => {
    return new Intl.NumberFormat('en-US', {
      style: 'currency',
      currency: 'USD'
    }).format(amount);
  };

  const isStudentSignedUpForCourse = (courseId: string) => {
    return accountHolder?.students?.some(student =>
      student.enrollments?.some(enrollment =>
        enrollment.courseId === courseId &&
        enrollment.paymentStatus === 'Paid' &&
        enrollment.enrollmentType !== 'Withdrawn' &&
        enrollment.enrollmentType !== 'Cancelled'
      )
    ) ?? false;
  };

  const hasPendingPaymentForCourse = (courseId: string) => {
    return accountHolder?.students?.some(student =>
      student.enrollments?.some(enrollment =>
        enrollment.courseId === courseId &&
        enrollment.paymentStatus === 'Pending' &&
        enrollment.enrollmentType !== 'Withdrawn' &&
        enrollment.enrollmentType !== 'Cancelled'
      )
    ) ?? false;
  };

  const openSignupModal = (course: Course) => {
    setError(null);
    setSuccessMessage(null);
    setSignupCourse(course);
    setSelectedStudentId(accountHolder?.students?.[0]?.id ?? '');
    setShowSignupModal(true);
  };

  const canCollectPaidCoursePayments = !!connectStatus?.isAvailable
    && !!connectStatus?.isConnected
    && !!connectStatus?.detailsSubmitted
    && !!connectStatus?.chargesEnabled
    && !!connectStatus?.payoutsEnabled;

  const isCheckingPaidCoursePayments = !!user && !isAdmin && (!hasLoadedConnectStatus || connectStatusLoading);

  const getPaymentUnavailableReason = () => {
    if (isCheckingPaidCoursePayments) {
      return 'Checking whether online payments are available for this organization.';
    }

    if (connectStatus?.unavailableReason) {
      return connectStatus.unavailableReason;
    }

    return 'Online payments are not available for this organization yet.';
  };

  const paymentUnavailableForCourse = (course: Course) => {
    return course.fee > 0 && course.currentEnrollment < course.maxCapacity && hasLoadedConnectStatus && !canCollectPaidCoursePayments;
  };

  const submitCourseSignup = async () => {
    if (!signupCourse || !selectedStudentId) return;

    if (signupCourse.fee > 0 && !canCollectPaidCoursePayments) {
      setError(getPaymentUnavailableReason());
      return;
    }

    try {
      setIsSigningUp(true);
      setError(null);
      setSuccessMessage(null);

      const response = await apiClient.post(`/api/courses/${signupCourse.id}/enrollments`, {
        studentId: selectedStudentId,
        paymentMethod: signupCourse.fee > 0 ? 2 : null,
        successUrl: signupCourse.fee > 0 ? `${window.location.origin}${tenantPath('/courses')}?checkout=success` : null,
        cancelUrl: signupCourse.fee > 0 ? `${window.location.origin}${tenantPath('/courses')}?checkout=cancel` : null
      });

      const responseData = await response.json();
      if (!response.ok) {
        throw new Error(responseData.message || 'Failed to sign up for course');
      }

      if (responseData.requiresCheckout && responseData.checkoutUrl) {
        window.location.assign(responseData.checkoutUrl);
        return;
      }

      setSuccessMessage(responseData.message || 'Course signup completed.');
      setShowSignupModal(false);
      setSignupCourse(null);
      await fetchMyAccountHolder();
      if (selectedSemester) {
        await fetchCoursesBySemester(selectedSemester);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to sign up for course');
    } finally {
      setIsSigningUp(false);
    }
  };

  const createCourse = async (courseData: {
    name: string;
    code?: string;
    description?: string;
    roomId?: string;
    maxCapacity: number;
    fee: number;
    periodCode?: string;
    startTime?: string;
    endTime?: string;
    ageGroup: string;
  }) => {
    try {
      setIsCreating(true);

      if (!selectedSemester) {
        throw new Error('No semester selected');
      }

      // Convert time strings to TimeSpan format if provided
      const createDto = {
        semesterId: selectedSemester,
        name: courseData.name,
        code: courseData.code || null,
        description: courseData.description || null,
        roomId: courseData.roomId || null,
        maxCapacity: courseData.maxCapacity,
        fee: courseData.fee,
        periodCode: courseData.periodCode || null,
        startTime: courseData.startTime ? courseData.startTime + ':00' : null,
        endTime: courseData.endTime ? courseData.endTime + ':00' : null,
        ageGroup: courseData.ageGroup
      };

      const response = await apiClient.post('/api/courses', createDto);

      if (!response.ok) {
        const errorData = await response.json();
        throw new Error(errorData.message || 'Failed to create course');
      }

      // Refresh the courses list
      await fetchCoursesBySemester(selectedSemester);
      
      setShowCreateModal(false);
      setError(null);
    } catch (err) {
      console.error('Error creating course:', err);
      setError(err instanceof Error ? err.message : 'Failed to create course');
    } finally {
      setIsCreating(false);
    }
  };

  // Course Edit Modal Component
  const CourseEditModal = () => {
    const [courseInstructors, setCourseInstructors] = useState<CourseInstructor[]>([]);
    const [loadingInstructors, setLoadingInstructors] = useState(false);
    const [addingInstructor, setAddingInstructor] = useState(false);
    const [newInstructor, setNewInstructor] = useState({
      accountHolderId: '',
      firstName: '',
      lastName: '',
      email: '',
      phone: '',
      isPrimary: false
    });

    // Fetch course instructors when modal opens
    useEffect(() => {
      if (showEditModal && editingCourse) {
        fetchCourseInstructors();
      }
    }, [showEditModal, editingCourse]);

    const fetchCourseInstructors = async () => {
      if (!editingCourse) return;
      
      try {
        setLoadingInstructors(true);

        const response = await apiClient.get(`/api/courses/${editingCourse.id}/instructors`);

        if (response.ok) {
          const instructors = await response.json();
          setCourseInstructors(instructors);
        }
      } catch (err) {
        console.error('Error fetching course instructors:', err);
      } finally {
        setLoadingInstructors(false);
      }
    };

    const addInstructor = async () => {
      if (!editingCourse) return;
      
      try {
        setAddingInstructor(true);

        const instructorData: CreateCourseInstructorPayload = {
          courseId: editingCourse.id,
          accountHolderId: newInstructor.accountHolderId || null,
          firstName: newInstructor.firstName,
          lastName: newInstructor.lastName,
          email: newInstructor.email || null,
          phone: newInstructor.phone || null,
          isPrimary: newInstructor.isPrimary
        };

        // If member is selected, get their info
        if (newInstructor.accountHolderId) {
          const member = availableMembers.find(m => m.id === newInstructor.accountHolderId);
          if (member) {
            instructorData.firstName = member.firstName;
            instructorData.lastName = member.lastName;
            instructorData.email = member.emailAddress;
          }
        }

        const response = await apiClient.post(`/api/courses/${editingCourse.id}/instructors`, instructorData);

        if (response.ok) {
          await fetchCourseInstructors();
          setNewInstructor({
            accountHolderId: '',
            firstName: '',
            lastName: '',
            email: '',
            phone: '',
            isPrimary: false
          });
        }
      } catch (err) {
        console.error('Error adding instructor:', err);
      } finally {
        setAddingInstructor(false);
      }
    };

    const removeInstructor = async (instructorId: string) => {
      if (!editingCourse) return;
      
      try {
        const response = await apiClient.delete(`/api/courses/${editingCourse.id}/instructors/${instructorId}`);

        if (response.ok) {
          await fetchCourseInstructors();
        }
      } catch (err) {
        console.error('Error removing instructor:', err);
      }
    };

    const handleMemberSelect = (accountHolderId: string) => {
      const member = availableMembers.find(m => m.id === accountHolderId);
      if (member) {
        setNewInstructor(prev => ({
          ...prev,
          accountHolderId,
          firstName: member.firstName,
          lastName: member.lastName,
          email: member.emailAddress
        }));
      } else {
        setNewInstructor(prev => ({
          ...prev,
          accountHolderId: '',
          firstName: '',
          lastName: '',
          email: ''
        }));
      }
    };

    const handleRoomChange = async (roomId: string) => {
      if (!editingCourse || !roomId) return;
      
      try {
        const updateDto = {
          name: editingCourse.name,
          code: editingCourse.code,
          description: editingCourse.description,
          roomId: roomId,
          maxCapacity: editingCourse.maxCapacity,
          fee: editingCourse.fee,
          periodCode: editingCourse.periodCode,
          startTime: null, // You might want to handle time properly here
          endTime: null,
          ageGroup: editingCourse.ageGroup
        };

        const response = await apiClient.put(`/api/courses/${editingCourse.id}`, updateDto);

        if (response.ok) {
          // Refresh the courses list to show updated room
          if (selectedSemester) {
            fetchCoursesBySemester(selectedSemester);
          } else if (activeSemester) {
            fetchCoursesBySemester(activeSemester.id);
          }
          
          // Update the editing course object
          const updatedCourse = await response.json();
          setEditingCourse(updatedCourse);
        }
      } catch (err) {
        console.error('Error updating course room:', err);
      }
    };

  if (!isAdmin || !showEditModal || !editingCourse) return null;

    return (
      <div className="fixed inset-0 bg-gray-600 bg-opacity-50 overflow-y-auto h-full w-full z-50">
        <div className="relative top-20 mx-auto p-5 border w-full max-w-4xl shadow-lg rounded-md bg-white">
          <div className="flex items-center justify-between mb-4">
            <h3 className="text-lg font-medium text-gray-900">
              Edit Course: {editingCourse.name}
            </h3>
            <button
              onClick={() => setShowEditModal(false)}
              className="text-gray-400 hover:text-gray-600"
            >
              <span className="sr-only">Close</span>
              <XMarkIcon className="h-6 w-6" />
            </button>
          </div>

          <div className="space-y-6">
            {/* Course Instructors Section */}
            <div>
              <h4 className="text-md font-medium text-gray-900 mb-4">Course Instructors</h4>
              
              {loadingInstructors ? (
                <div className="text-center py-4">
                  <div className="animate-spin rounded-full h-8 w-8 border-b-2 border-primary-600 mx-auto"></div>
                </div>
              ) : (
                <div className="space-y-2 mb-4">
                  {courseInstructors.length === 0 ? (
                    <p className="text-gray-500 text-sm">No instructors assigned to this course.</p>
                  ) : (
                    courseInstructors.map((instructor) => (
                      <div key={instructor.id} className="flex items-center justify-between p-3 border rounded-md">
                        <div>
                          <p className="font-medium">
                            {instructor.firstName} {instructor.lastName}
                            {instructor.isPrimary && (
                              <span className="ml-2 text-xs bg-blue-100 text-blue-800 px-2 py-1 rounded">
                                Primary
                              </span>
                            )}
                            {instructor.accountHolder && (
                              <span className="ml-2 text-xs bg-green-100 text-green-800 px-2 py-1 rounded">
                                Organization Member
                              </span>
                            )}
                          </p>
                          {instructor.email && (
                            <p className="text-sm text-gray-600">{instructor.email}</p>
                          )}
                        </div>
                        <button
                          onClick={() => removeInstructor(instructor.id)}
                          className="text-red-600 hover:text-red-800 text-sm"
                        >
                          Remove
                        </button>
                      </div>
                    ))
                  )}
                </div>
              )}

              {/* Add Instructor Form */}
              <div className="border-t pt-4">
                <h5 className="text-sm font-medium text-gray-900 mb-3">Add Instructor</h5>
                <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      Select Organization Member (Optional)
                    </label>
                    <select
                      value={newInstructor.accountHolderId}
                      onChange={(e) => handleMemberSelect(e.target.value)}
                      className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                    >
                      <option value="">Select a member or add external instructor...</option>
                      {availableMembers.map((member) => (
                        <option key={member.id} value={member.id}>
                          {member.firstName} {member.lastName} ({member.emailAddress})
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      Primary Instructor
                    </label>
                    <input
                      type="checkbox"
                      checked={newInstructor.isPrimary}
                      onChange={(e) => setNewInstructor(prev => ({ ...prev, isPrimary: e.target.checked }))}
                      className="mt-1 h-4 w-4 text-primary-600 focus:ring-primary-500 border-gray-300 rounded"
                    />
                  </div>

                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      First Name
                    </label>
                    <input
                      type="text"
                      value={newInstructor.firstName}
                      onChange={(e) => setNewInstructor(prev => ({ ...prev, firstName: e.target.value }))}
                      className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                      disabled={!!newInstructor.accountHolderId}
                    />
                  </div>

                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      Last Name
                    </label>
                    <input
                      type="text"
                      value={newInstructor.lastName}
                      onChange={(e) => setNewInstructor(prev => ({ ...prev, lastName: e.target.value }))}
                      className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                      disabled={!!newInstructor.accountHolderId}
                    />
                  </div>

                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      Email
                    </label>
                    <input
                      type="email"
                      value={newInstructor.email}
                      onChange={(e) => setNewInstructor(prev => ({ ...prev, email: e.target.value }))}
                      className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                      disabled={!!newInstructor.accountHolderId}
                    />
                  </div>

                  <div>
                    <label className="block text-sm font-medium text-gray-700">
                      Phone
                    </label>
                    <input
                      type="tel"
                      value={newInstructor.phone}
                      onChange={(e) => setNewInstructor(prev => ({ ...prev, phone: e.target.value }))}
                      className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                    />
                  </div>
                </div>

                <div className="flex justify-end mt-4">
                  <button
                    onClick={addInstructor}
                    disabled={addingInstructor || (!newInstructor.firstName || !newInstructor.lastName)}
                    className="px-4 py-2 border border-transparent rounded-md shadow-sm text-sm font-medium text-white bg-primary-600 hover:bg-primary-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500 disabled:opacity-50 disabled:cursor-not-allowed"
                  >
                    {addingInstructor ? 'Adding...' : 'Add Instructor'}
                  </button>
                </div>
              </div>
            </div>

            {/* Room Assignment Section */}
            <div>
              <h4 className="text-md font-medium text-gray-900 mb-4">Room Assignment</h4>
              
              <div className="space-y-4">
                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">
                    Current Room
                  </label>
                  {editingCourse?.room ? (
                    <div className="p-3 bg-gray-50 rounded-md">
                      <p className="font-medium">{editingCourse.room.name}</p>
                      <p className="text-sm text-gray-600">
                        Capacity: {editingCourse.room.capacity} | Course Max: {editingCourse.maxCapacity}
                      </p>
                    </div>
                  ) : (
                    <p className="text-gray-500 text-sm">No room currently assigned</p>
                  )}
                </div>

                <div>
                  <label className="block text-sm font-medium text-gray-700 mb-2">
                    Assign New Room
                  </label>
                  <select
                    onChange={(e) => handleRoomChange(e.target.value)}
                    className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                    defaultValue=""
                  >
                    <option value="">Select a room...</option>
                    {availableRooms
                      .filter(room => room.capacity >= editingCourse?.maxCapacity)
                      .map(room => (
                        <option key={room.id} value={room.id}>
                          {room.name} (Capacity: {room.capacity})
                        </option>
                      ))}
                  </select>
                  {roomError && (
                    <p className="mt-1 text-sm text-red-600">
                      {roomError}
                    </p>
                  )}
                  {editingCourse && !roomError && availableRooms.filter(room => room.capacity >= editingCourse.maxCapacity).length === 0 && (
                    <p className="mt-1 text-sm text-amber-600">
                      No rooms available with capacity ≥ {editingCourse.maxCapacity}
                    </p>
                  )}
                </div>
              </div>
            </div>

            <div className="flex justify-end space-x-3 pt-4 border-t">
              <button
                onClick={() => setShowEditModal(false)}
                className="px-4 py-2 border border-gray-300 rounded-md shadow-sm text-sm font-medium text-gray-700 bg-white hover:bg-gray-50 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500"
              >
                Close
              </button>
            </div>
          </div>
        </div>
      </div>
    );
  };

  // Course Creation Modal Component
  const CourseCreateModal = () => {
    const [formData, setFormData] = useState({
      name: '',
      code: '',
      description: '',
      roomId: '',
      maxCapacity: 20,
      fee: 0,
      periodCode: '',
      startTime: '',
      endTime: '',
      ageGroup: ''
    });

    const handleSubmit = async (e: React.FormEvent) => {
      e.preventDefault();
      if (!formData.name || !formData.ageGroup) {
        setError('Course name and age group are required');
        return;
      }
      await createCourse(formData);
    };

    const handleChange = (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) => {
      const { name, value } = e.target;
      setFormData(prev => ({
        ...prev,
        [name]: name === 'maxCapacity' || name === 'fee' ? Number(value) : value
      }));
    };

  if (!canCreateCourses || !showCreateModal) return null;

    return (
      <div className="fixed inset-0 bg-gray-600 bg-opacity-50 overflow-y-auto h-full w-full z-50">
        <div className="relative top-20 mx-auto p-5 border w-full max-w-2xl shadow-lg rounded-md bg-white">
          <div className="flex items-center justify-between mb-4">
            <h3 className="text-lg font-medium text-gray-900">Create New Course</h3>
            <button
              onClick={() => setShowCreateModal(false)}
              className="text-gray-400 hover:text-gray-600"
            >
              <span className="sr-only">Close</span>
              <XMarkIcon className="h-6 w-6" />
            </button>
          </div>

          <form onSubmit={handleSubmit} className="space-y-4">
            <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div>
                <label htmlFor="name" className="block text-sm font-medium text-gray-700">
                  Course Name *
                </label>
                <input
                  type="text"
                  id="name"
                  data-testid="course-name-input"
                  name="name"
                  required
                  value={formData.name}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                  placeholder="e.g., Introduction to Programming"
                />
              </div>

              <div>
                <label htmlFor="code" className="block text-sm font-medium text-gray-700">
                  Course Code
                </label>
                <input
                  type="text"
                  id="code"
                  data-testid="course-code-input"
                  name="code"
                  value={formData.code}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                  placeholder="e.g., CS101"
                />
              </div>

              <div>
                <label htmlFor="ageGroup" className="block text-sm font-medium text-gray-700">
                  Age Group *
                </label>
                <select
                  id="ageGroup"
                  data-testid="course-age-group-select"
                  name="ageGroup"
                  required
                  value={formData.ageGroup}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                >
                  <option value="">Select age group...</option>
                  <option value="Children">Children (5-12)</option>
                  <option value="Teens">Teens (13-17)</option>
                  <option value="Adults">Adults (18+)</option>
                  <option value="All Ages">All Ages</option>
                </select>
              </div>

              <div>
                <label htmlFor="maxCapacity" className="block text-sm font-medium text-gray-700">
                  Max Capacity
                </label>
                <input
                  type="number"
                  id="maxCapacity"
                  data-testid="course-max-capacity-input"
                  name="maxCapacity"
                  min="1"
                  value={formData.maxCapacity}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                />
              </div>

              <div>
                <label htmlFor="roomId" className="block text-sm font-medium text-gray-700">
                  Room (Optional)
                </label>
                <select
                  id="roomId"
                  data-testid="course-room-select"
                  name="roomId"
                  value={formData.roomId}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                >
                  <option value="">Select a room...</option>
                  {availableRooms
                    .filter(room => room.capacity >= formData.maxCapacity)
                    .map(room => (
                      <option key={room.id} value={room.id}>
                        {room.name} (Capacity: {room.capacity})
                      </option>
                    ))}
                </select>
                {roomError && (
                  <p className="mt-1 text-sm text-red-600">
                    {roomError}
                  </p>
                )}
                {formData.maxCapacity > 0 && !roomError && availableRooms.filter(room => room.capacity >= formData.maxCapacity).length === 0 && (
                  <p className="mt-1 text-sm text-amber-600">
                    No rooms available with capacity ≥ {formData.maxCapacity}. Consider reducing max capacity or leave room unassigned.
                  </p>
                )}
              </div>

              <div>
                <label htmlFor="fee" className="block text-sm font-medium text-gray-700">
                  Course Fee ($)
                </label>
                <input
                  type="number"
                  id="fee"
                  data-testid="course-fee-input"
                  name="fee"
                  min="0"
                  step="0.01"
                  value={formData.fee}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                />
              </div>

              <div>
                <label htmlFor="periodCode" className="block text-sm font-medium text-gray-700">
                  Period Code
                </label>
                <input
                  type="text"
                  id="periodCode"
                  data-testid="course-period-code-input"
                  name="periodCode"
                  value={formData.periodCode}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                  placeholder="e.g., MW 2:00-3:30 PM"
                />
              </div>

              <div>
                <label htmlFor="startTime" className="block text-sm font-medium text-gray-700">
                  Start Time
                </label>
                <input
                  type="time"
                  id="startTime"
                  data-testid="course-start-time-input"
                  name="startTime"
                  value={formData.startTime}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                />
              </div>

              <div>
                <label htmlFor="endTime" className="block text-sm font-medium text-gray-700">
                  End Time
                </label>
                <input
                  type="time"
                  id="endTime"
                  data-testid="course-end-time-input"
                  name="endTime"
                  value={formData.endTime}
                  onChange={handleChange}
                  className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                />
              </div>
            </div>

            <div>
              <label htmlFor="description" className="block text-sm font-medium text-gray-700">
                Description
              </label>
              <textarea
                id="description"
                data-testid="course-description-input"
                name="description"
                rows={3}
                value={formData.description}
                onChange={handleChange}
                className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
                placeholder="Course description..."
              />
            </div>

            <div className="flex justify-end space-x-3 pt-4">
              <button
                type="button"
                onClick={() => setShowCreateModal(false)}
                className="px-4 py-2 border border-gray-300 rounded-md shadow-sm text-sm font-medium text-gray-700 bg-white hover:bg-gray-50 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500"
              >
                Cancel
              </button>
              <button
                type="submit"
                data-testid="save-course-btn"
                disabled={isCreating}
                className="px-4 py-2 border border-transparent rounded-md shadow-sm text-sm font-medium text-white bg-primary-600 hover:bg-primary-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500 disabled:opacity-50 disabled:cursor-not-allowed"
              >
                {isCreating ? 'Creating...' : 'Create Course'}
              </button>
            </div>
          </form>
        </div>
      </div>
    );
  };

  const CourseSignupModal = () => {
    if (!showSignupModal || !signupCourse) return null;

    const students = accountHolder?.students ?? [];
    const selectedStudent = students.find(student => student.id === selectedStudentId);
    const isWaitlist = signupCourse.currentEnrollment >= signupCourse.maxCapacity;
    const requiresPayment = signupCourse.fee > 0 && !isWaitlist;
    const paymentUnavailable = requiresPayment && hasLoadedConnectStatus && !canCollectPaidCoursePayments;

    return (
      <div className="fixed inset-0 bg-gray-600 bg-opacity-50 overflow-y-auto h-full w-full z-50">
        <div data-testid="course-signup-modal" className="relative top-20 mx-auto p-5 border w-full max-w-xl shadow-lg rounded-md bg-white">
          <div className="flex items-center justify-between mb-4">
            <h3 className="text-lg font-medium text-gray-900">Sign Up for {signupCourse.name}</h3>
            <button
              onClick={() => setShowSignupModal(false)}
              className="text-gray-400 hover:text-gray-600"
            >
              <span className="sr-only">Close</span>
              <XMarkIcon className="h-6 w-6" />
            </button>
          </div>

          <div className="space-y-5">
            <div className="rounded-md border border-gray-200 p-4">
              <div className="flex items-center justify-between">
                <div>
                  <p className="font-medium text-gray-900">{signupCourse.name}</p>
                  <p className="text-sm text-gray-600">
                    {signupCourse.currentEnrollment} / {signupCourse.maxCapacity} students enrolled
                  </p>
                </div>
                <div className="text-right">
                  <p className="text-sm text-gray-500">Fee</p>
                  <p className="font-semibold text-gray-900">{formatCurrency(signupCourse.fee)}</p>
                </div>
              </div>
              {isWaitlist && (
                <p className="mt-3 text-sm text-amber-700 bg-amber-50 border border-amber-200 rounded-md px-3 py-2">
                  This course is full. Your child will be added to the waitlist and no payment will be collected now.
                </p>
              )}
            </div>

            <div>
              <label htmlFor="studentId" className="block text-sm font-medium text-gray-700">
                Student
              </label>
              <select
                id="studentId"
                data-testid="course-signup-student-select"
                value={selectedStudentId}
                onChange={(event) => setSelectedStudentId(event.target.value)}
                className="mt-1 block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500"
              >
                {students.length === 0 ? (
                  <option value="">Add a student from your account first</option>
                ) : (
                  students.map(student => (
                    <option key={student.id} value={student.id}>
                      {student.firstName} {student.lastName}
                    </option>
                  ))
                )}
              </select>
            </div>

            {requiresPayment && (
              <div>
                <div className="mt-1 flex items-center gap-2">
                  <CreditCardIcon className="h-5 w-5 text-gray-400" />
                  <div className="block w-full rounded-md border border-gray-300 bg-gray-50 px-3 py-2 text-sm text-gray-700">
                    Secure Stripe Checkout
                  </div>
                </div>
                <p className="mt-2 text-sm text-gray-600">
                  {formatCurrency(signupCourse.fee)} will be charged in Stripe for {selectedStudent?.firstName || 'this student'}. The course will show as paid after checkout confirmation returns.
                </p>
                {paymentUnavailable && (
                  <div className="mt-3 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-sm text-amber-800">
                    <p>{getPaymentUnavailableReason()}</p>
                    <p className="mt-1">
                      {isAdmin
                        ? 'Connect Stripe in System Settings before members can pay for courses online.'
                        : 'Contact your organization administrator to enable online payments or arrange payment outside the app.'}
                    </p>
                  </div>
                )}
              </div>
            )}

            <div className="flex justify-end space-x-3 pt-2">
              <button
                type="button"
                onClick={() => setShowSignupModal(false)}
                className="px-4 py-2 border border-gray-300 rounded-md shadow-sm text-sm font-medium text-gray-700 bg-white hover:bg-gray-50 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500"
              >
                Cancel
              </button>
              <button
                type="button"
                onClick={submitCourseSignup}
                data-testid="confirm-course-signup-button"
                disabled={isSigningUp || !selectedStudentId || paymentUnavailable}
                className="px-4 py-2 border border-transparent rounded-md shadow-sm text-sm font-medium text-white bg-primary-600 hover:bg-primary-700 focus:outline-none focus:ring-2 focus:ring-offset-2 focus:ring-primary-500 disabled:opacity-50 disabled:cursor-not-allowed"
              >
                {isSigningUp
                  ? 'Signing up...'
                  : isWaitlist
                    ? 'Join Waitlist'
                    : requiresPayment && paymentUnavailable
                      ? 'Payment unavailable'
                      : requiresPayment
                        ? 'Pay and Sign Up'
                        : 'Sign Up'}
              </button>
            </div>
          </div>
        </div>
      </div>
    );
  };

  if (loading) {
    return (
      <Layout>
        <main className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
          <div className="text-center">
            <div className="animate-spin rounded-full h-32 w-32 border-b-2 border-primary-600 mx-auto"></div>
            <p className="mt-4 text-gray-600">Loading courses...</p>
          </div>
        </main>
      </Layout>
    );
  }

  return (
    <Layout>
      <main className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 py-8">
        {/* Header */}
        <div className="mb-6">
          <div className="flex items-center justify-between">
            <div className="flex items-center">
              <BookOpenIcon className="h-8 w-8 text-primary-600" />
              <h1 className="ml-3 text-2xl font-bold text-gray-900">Courses</h1>
            </div>
            {canCreateCourses && (
              <div className="flex space-x-3">
                {isAdmin && (
                  <Link href={tenantPath('/semesters')} className="btn btn-secondary">
                    <CalendarIcon className="h-5 w-5" />
                    Manage Semesters
                  </Link>
                )}
                  <button 
                    data-testid="add-course-btn"
                    onClick={() => setShowCreateModal(true)}
                    disabled={!selectedSemester}
                    className="btn btn-primary disabled:opacity-50 disabled:cursor-not-allowed"
                  >
                    <PlusIcon className="h-5 w-5" />
                    Add Course
                  </button>
                </div>
              )}
            </div>
          </div>

          {error && (
            <div className="mb-6 bg-red-50 border border-red-200 rounded-md p-4">
              <p className="text-red-600">{error}</p>
            </div>
          )}

          {successMessage && (
            <div className="mb-6 bg-green-50 border border-green-200 rounded-md p-4">
              <p className="text-green-700">{successMessage}</p>
            </div>
          )}

          {/* Semester Selection */}
          <div className="mb-8">
            <div className="flex items-center justify-between">
              <div>
                <h2 className="text-lg font-medium text-gray-900">Select Semester</h2>
                <p className="text-sm text-gray-600">
                  {activeSemester && selectedSemester === activeSemester.id && (
                    <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-green-100 text-green-800 mr-2">
                      Active Semester
                    </span>
                  )}
                  View courses for a specific semester period
                </p>
              </div>
              {semesters.length > 0 && (
                <select
                  data-testid="semester-select"
                  value={selectedSemester}
                  onChange={(e) => setSelectedSemester(e.target.value)}
                  className="block w-full border-gray-300 rounded-md shadow-sm focus:ring-primary-500 focus:border-primary-500 text-sm"
                >
                  <option value="">Select a semester...</option>
                  {semesters.map((semester) => (
                    <option key={semester.id} value={semester.id}>
                      {semester.name} ({formatDate(semester.startDate)} - {formatDate(semester.endDate)})
                    </option>
                  ))}
                </select>
              )}
            </div>
          </div>

          {/* Current Semester Info */}
          {selectedSemester && (
            <div className="mb-8">
              {(() => {
                const currentSemester = semesters.find(s => s.id === selectedSemester);
                if (!currentSemester) return null;
                
                return (
                  <div className="bg-white rounded-lg shadow p-6">
                    <div className="flex items-center justify-between">
                      <div>
                        <h3 className="text-xl font-semibold text-gray-900">{currentSemester.name}</h3>
                        <p className="text-gray-600">{currentSemester.code}</p>
                      </div>
                      <div className="text-right">
                        <div className="flex items-center text-sm text-gray-600 mb-1">
                          <CalendarIcon className="h-4 w-4 mr-1" />
                          <span>{formatDate(currentSemester.startDate)} - {formatDate(currentSemester.endDate)}</span>
                        </div>
                        <div className="flex items-center text-sm text-gray-600">
                          <BookOpenIcon className="h-4 w-4 mr-1" />
                          <span>{courses.length} course{courses.length !== 1 ? 's' : ''}</span>
                        </div>
                      </div>
                    </div>
                  </div>
                );
              })()}
            </div>
          )}

          {/* Courses Grid */}
          {courses.length === 0 && selectedSemester ? (
            <div className="text-center py-12">
              <BookOpenIcon className="h-12 w-12 text-gray-400 mx-auto mb-4" />
              <h3 className="text-lg font-medium text-gray-900 mb-2">No courses found</h3>
              <p className="text-gray-600 mb-6">
                There are no courses scheduled for the selected semester.
              </p>
              {canCreateCourses && (
                <button 
                  data-testid="add-first-course-btn"
                  onClick={() => setShowCreateModal(true)}
                  disabled={!selectedSemester}
                  className="btn btn-primary disabled:opacity-50 disabled:cursor-not-allowed"
                >
                  <PlusIcon className="h-5 w-5" />
                  Add First Course
                </button>
              )}
            </div>
          ) : (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
              {courses.map((course) => (
                <div key={course.id} data-testid={`course-${course.name.replace(/\s+/g, '-').toLowerCase()}`} className="bg-white rounded-lg shadow hover:shadow-md transition-shadow">
                  <div className="p-6">
                    {/* Course Header */}
                    <div className="mb-4">
                      <div className="flex items-start justify-between">
                        <div className="flex-1 min-w-0">
                          <h3 className="text-lg font-semibold text-gray-900 truncate">
                            {course.name}
                          </h3>
                          {course.code && (
                            <p className="text-sm text-gray-600 font-mono">{course.code}</p>
                          )}
                        </div>
                        <span className="ml-2 inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-blue-100 text-blue-800">
                          {course.ageGroup}
                        </span>
                      </div>
                      {course.description && (
                        <p className="mt-2 text-sm text-gray-600 line-clamp-2">
                          {course.description}
                        </p>
                      )}
                    </div>

                    {/* Course Details */}
                    <div className="space-y-2 mb-4">
                      {course.room && (
                        <div className="flex items-center text-sm text-gray-600">
                          <MapPinIcon className="h-4 w-4 mr-2 flex-shrink-0" />
                          <span>{course.room.name} (Capacity: {course.room.capacity})</span>
                        </div>
                      )}
                      
                      {course.periodCode && (
                        <div className="flex items-center text-sm text-gray-600">
                          <ClockIcon className="h-4 w-4 mr-2 flex-shrink-0" />
                          <span>{course.periodCode}</span>
                        </div>
                      )}

                      <div className="flex items-center text-sm text-gray-600">
                        <UserGroupIcon className="h-4 w-4 mr-2 flex-shrink-0" />
                        <span>
                          {course.currentEnrollment} / {course.maxCapacity} students
                        </span>
                      </div>

                      {course.fee > 0 && (
                        <div className="flex items-center text-sm text-gray-600">
                          <CurrencyDollarIcon className="h-4 w-4 mr-2 flex-shrink-0" />
                          <span data-testid={`course-fee-${course.name.replace(/\s+/g, '-').toLowerCase()}`}>{formatCurrency(course.fee)}</span>
                        </div>
                      )}
                    </div>

                    {/* Instructors */}
                    {course.instructorNames && course.instructorNames.length > 0 && (
                      <div className="mb-4">
                        <div className="flex items-center text-sm text-gray-600 mb-1">
                          <AcademicCapIcon className="h-4 w-4 mr-2" />
                          <span>Instructor{course.instructorNames.length > 1 ? 's' : ''}:</span>
                        </div>
                        <div className="pl-6">
                          {course.instructorNames?.map((name, index) => (
                            <span key={index} className="text-sm text-gray-700">
                              {name}
                              {index < (course.instructorNames?.length || 0) - 1 && ', '}
                            </span>
                          ))}
                        </div>
                      </div>
                    )}

                    {/* Progress Bar */}
                    <div className="mb-4">
                      <div className="flex items-center justify-between text-sm text-gray-600 mb-1">
                        <span>Enrollment</span>
                        <span>{Math.round((course.currentEnrollment / course.maxCapacity) * 100)}%</span>
                      </div>
                      <div className="w-full bg-gray-200 rounded-full h-2">
                        <div
                          className={`h-2 rounded-full ${
                            course.currentEnrollment >= course.maxCapacity
                              ? 'bg-red-500'
                              : course.currentEnrollment >= course.maxCapacity * 0.8
                              ? 'bg-yellow-500'
                              : 'bg-green-500'
                          }`}
                          style={{
                            width: `${Math.min((course.currentEnrollment / course.maxCapacity) * 100, 100)}%`
                          }}
                        ></div>
                      </div>
                    </div>

                    {/* Actions */}
                    <div className="flex space-x-2">
                      <Link
                        href={tenantPath(`/courses/${course.id}`)}
                        data-testid={`course-details-${course.name.replace(/\s+/g, '-').toLowerCase()}`}
                        className="flex-1 btn btn-secondary text-sm py-2 text-center"
                      >
                        View Details
                      </Link>
                      {canSignUpForCourses && !isAdmin && (
                        <button
                          data-testid={`course-signup-${course.name.replace(/\s+/g, '-').toLowerCase()}`}
                          onClick={() => openSignupModal(course)}
                          disabled={isStudentSignedUpForCourse(course.id)
                            || (accountHolder?.students?.length ?? 0) === 0
                            || (course.fee > 0 && course.currentEnrollment < course.maxCapacity && (isCheckingPaidCoursePayments || paymentUnavailableForCourse(course))) }
                          className="flex-1 btn btn-primary text-sm py-2 disabled:opacity-50 disabled:cursor-not-allowed"
                        >
                          {isStudentSignedUpForCourse(course.id)
                            ? 'Signed Up'
                            : (accountHolder?.students?.length ?? 0) === 0
                              ? 'Add Student'
                              : course.fee > 0 && course.currentEnrollment < course.maxCapacity && isCheckingPaidCoursePayments
                                ? 'Checking payment...'
                              : course.fee > 0 && course.currentEnrollment < course.maxCapacity && paymentUnavailableForCourse(course)
                                ? 'Payment unavailable'
                              : hasPendingPaymentForCourse(course.id)
                                ? 'Complete Payment'
                              : course.currentEnrollment >= course.maxCapacity
                                ? 'Waitlist'
                                : course.fee > 0
                                  ? 'Pay & Sign Up'
                                  : 'Sign Up'}
                        </button>
                      )}
                      {isAdmin && (
                        <button 
                          onClick={() => openEditModal(course)}
                          className="btn btn-secondary text-sm py-2 px-3"
                        >
                          Edit
                        </button>
                      )}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          )}

        {/* Course Creation Modal */}
        <CourseCreateModal />

        {/* Course Edit Modal */}
        <CourseEditModal />

        {/* Course Signup Modal */}
        <CourseSignupModal />
      </main>
    </Layout>
  );
}
