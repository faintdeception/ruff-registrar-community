using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using StudentRegistrar.E2E.Tests.Base;
using StudentRegistrar.E2E.Tests.Pages;
using Xunit;

namespace StudentRegistrar.E2E.Tests.Tests.RoleBasedTests;

public class AdminTests : BaseTest
{
    [Fact]
    [Trait("Suite", "SaaSCompatibility")]
    public void Admin_Should_Login_Successfully()
    {
        // Arrange
    NavigateToHome();
    WaitForPageLoad();
    WaitForUrlContains("/login");

        // Act - Login as admin
        var loginPage = new LoginPage(Driver);
        var username = Configuration["TestCredentials:AdminUser:Username"] ?? "admin1";
        var password = Configuration["TestCredentials:AdminUser:Password"] ?? "AdminPass123!";
        
    loginPage.Login(username, password);
    WaitForPageLoad();
    WaitForUrlContains("/");

        // Assert - Should be logged in and see admin navigation
        Assert.DoesNotContain("/login", Driver.Url);
        var homePage = new HomePage(Driver);
        Assert.True(homePage.IsLoggedIn());
        
        // Verify admin-specific navigation is visible
        Assert.Contains("Students", Driver.PageSource);
        Assert.Contains("Semesters", Driver.PageSource);
    }

    [Fact]
    public void Admin_Should_Create_Member_Successfully()
    {
        // Arrange - Login as admin
        LoginAsAdmin();

        // Act - Navigate to members page using test ID
        var membersCard = Driver.FindElement(By.CssSelector("[data-testid='members-card']"));
    membersCard.Click();
    WaitForPageLoad();
    WaitUntil(d => d.Url.Contains("/members") && d.PageSource.Contains("Members Management"));

        // Assert - Should be on members page
        Assert.Contains("/members", Driver.Url);
        Assert.Contains("Members Management", Driver.PageSource);

        // Click Create Member button
        var createMemberButton = Driver.FindElement(By.Id("create-member-button"));
    createMemberButton.Click();
    WaitUntil(d => d.PageSource.Contains("Create Member") || d.FindElements(By.Id("member-first-name")).Any());

        // Fill in member form
        var firstNameField = Driver.FindElement(By.Id("member-first-name"));
        var lastNameField = Driver.FindElement(By.Id("member-last-name"));
        var emailField = Driver.FindElement(By.Id("member-email"));
        var mobilePhoneField = Driver.FindElement(By.Id("member-mobile-phone"));
        var streetField = Driver.FindElement(By.Id("member-street"));
        var cityField = Driver.FindElement(By.Id("member-city"));
        var stateField = Driver.FindElement(By.Id("member-state"));

        // Enter test member data
        var timestamp = DateTime.Now.Ticks.ToString().Substring(10); // Last 8 digits for uniqueness
        firstNameField.SendKeys("Test");
        lastNameField.SendKeys($"Member{timestamp}");
        emailField.SendKeys($"testmember{timestamp}@example.com");
        mobilePhoneField.SendKeys("555-0123");
        streetField.SendKeys("123 Test St");
        cityField.SendKeys("TestCity");
        stateField.SendKeys("CA");

        // Submit the form
        var submitButton = Driver.FindElement(By.Id("submit-create-member"));
    submitButton.Click();
    WaitForPageLoad();
    // Wait for success or error indication
    WaitUntil(d => d.PageSource.Contains("Member created successfully!") || d.PageSource.Contains("error") || d.PageSource.Contains("Error"), 15);

        // Assert - Member should be created successfully
        // First check if there's an error message instead of success
        var wait = new WebDriverWait(Driver, TimeSpan.FromSeconds(15));
        
        try 
        {
            // Wait for either success or error message to appear
            var messageElement = wait.Until(driver => 
            {
                try 
                {
                    // Check for success message first
                    var successElement = driver.FindElement(By.CssSelector("[data-testid='success-message']"));
                    if (successElement.Displayed) return successElement;
                    
                    // Check for error message if no success
                    var errorElement = driver.FindElement(By.Id("error-message"));
                    if (errorElement.Displayed) return errorElement;
                    
                    // Check for general error text or validation errors
                    var errorElements = driver.FindElements(By.CssSelector("[data-testid='error-message'], .text-red-500, .text-red-600, .text-red-800"));
                    foreach (var elem in errorElements)
                    {
                        if (elem.Displayed && !string.IsNullOrWhiteSpace(elem.Text))
                        {
                            return elem;
                        }
                    }
                    
                    return null;
                }
                catch (NoSuchElementException)
                {
                    // If no message elements exist yet, check if form is still visible
                    try
                    {
                        var form = driver.FindElement(By.Id("submit-create-member"));
                        if (form.Displayed) return null; // Still processing
                    }
                    catch (NoSuchElementException) { }
                    
                    return null;
                }
            });
            
            // Check what type of message we got
            if (messageElement != null && messageElement.GetDomAttribute("data-testid") == "success-message")
            {
                Assert.Contains("Member created successfully!", messageElement.Text);
                
                // Verify the new member appears in the list
                Assert.Contains($"Test Member{timestamp}", Driver.PageSource);
                Assert.Contains($"testmember{timestamp}@example.com", Driver.PageSource);
            }
            else if (messageElement != null && messageElement.GetDomAttribute("id") == "error-message")
            {
                var errorText = messageElement.Text;
                throw new Exception($"Member creation failed with error: {errorText}");
            }
            else
            {
                throw new Exception("No recognizable success or error message found");
            }
        }
        catch (WebDriverTimeoutException)
        {
            // If no message appears, fail with more helpful information
            var currentUrl = Driver.Url;
            var pageTitle = Driver.Title;
            var pageSource = Driver.PageSource;
            
            // Check for any visible errors on the page
            var hasErrorOnPage = pageSource.Contains("error") || pageSource.Contains("Error") || pageSource.Contains("failed") || pageSource.Contains("Failed");
            var debugInfo = hasErrorOnPage ? "Page contains error text" : "No obvious error text found";
            
            // Look for specific error messages
            var errorPattern = new System.Text.RegularExpressions.Regex(@"(error|Error|failed|Failed)[^<]*");
            var errorMatches = errorPattern.Matches(pageSource);
            var errorText = errorMatches.Count > 0 ? string.Join("; ", errorMatches.Take(3).Select(m => m.Value.Trim())) : "No specific errors found";
            
            throw new Exception($"No success or error message appeared after member creation. Current URL: {currentUrl}, Page Title: {pageTitle}, Debug: {debugInfo}, Errors: {errorText}");
        }
    }

    // [Fact]
    // public void Admin_Should_Access_Student_Management()
    // {
    //     // Arrange - Login as admin
    //     LoginAsAdmin();

    //     // Act - Navigate to students page
    //     var studentsLink = Driver.FindElement(By.LinkText("Students"));
    //     studentsLink.Click();
    //     WaitForPageLoad();

    //     // Assert - Should be on students page
    //     Driver.Url.Should().Contain("/students", "Should navigate to students page");
    //     Driver.PageSource.Should().ContainEquivalentOf("student");
    // }

    [Fact]
    [Trait("Suite", "SaaSCompatibility")]
    public void Admin_Should_Access_Semester_Management()
    {
        // Arrange - Login as admin
        LoginAsAdmin();

        // Act - Navigate to semesters page
        var navigationPage = new NavigationPage(Driver);
        navigationPage.ClickSemesters();
        WaitForPageLoad();
        WaitUntil(d => d.Url.Contains("/semesters") || d.PageSource.Contains("semester", StringComparison.OrdinalIgnoreCase));

        // Assert - Should be on semesters page
        Assert.Contains("/semesters", Driver.Url);
        Assert.Contains("semester", Driver.PageSource, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Admin_Should_Access_All_Navigation_Links()
    {
        // Arrange - Login as admin
        LoginAsAdmin();

        // Act & Assert - Test each navigation link
        var navigationLinks = new[]
        {
            ("nav-account", "/account-holder"),
            // ("Students", "/students"),
            ("nav-courses", "/courses"),
            ("nav-semesters", "/semesters"),
            ("nav-rooms", "/rooms"),
            // ("Enrollments", "/enrollments"),
            // ("Grades", "/grades"),
            ("nav-educators", "/educators")
        };

        foreach (var (testId, expectedUrl) in navigationLinks)
        {
            // The nav bar is rendered on every page, so click each link client-side.
            // A full-page reload on localhost would drop the Keycloak session and hide
            // authenticated-only nav items like nav-account.
            var link = Driver.FindElement(By.CssSelector($"[data-testid='{testId}']"));
            ClickWithOverlayFallback(link);
            WaitForPageLoad();
            WaitForUrlContains(expectedUrl);

            // Verify navigation worked
            Assert.Contains(expectedUrl, Driver.Url);
        }
    }

    [Fact]
    public void Admin_Should_Create_New_Semester_Successfully()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // Verify we can access the semesters page
        Assert.True(semestersPage.IsOnSemestersPage());

        // Get initial semester count
        var initialCount = semestersPage.GetSemesterCount();

        // Generate unique semester data for this test
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Test Semester {timestamp}";
        var semesterCode = $"TS{timestamp.Substring(8)}"; // Use time portion for shorter code
        var currentYear = DateTime.Now.Year;
        var startDate = $"8/15/{currentYear}"; // Fall semester start
        var endDate = $"12/15/{currentYear}";   // Fall semester end
        var regStartDate = $"6/1/{currentYear}"; // Registration starts in summer
        var regEndDate = $"8/1/{currentYear}";   // Registration ends before semester

        // Act - Create new semester
        semestersPage.ClickCreateSemester();
        // semestersPage.IsCreateFormVisible().Should().BeTrue("Create form should be visible");

        semestersPage.FillSemesterForm(
            name: semesterName,
            code: semesterCode,
            startDate: DateTime.Parse(startDate),
            endDate: DateTime.Parse(endDate),
            regStartDate: DateTime.Parse(regStartDate),
            regEndDate: DateTime.Parse(regEndDate),
            isActive: true
        );

        semestersPage.SaveSemester();

        // Assert - Verify semester was created
    WaitForPageLoad();
    WaitUntil(d => d.PageSource.Contains(semesterName), 15, 300, "Semester name did not appear after creation");

        // Check if we're back on the semesters list page
        Assert.True(semestersPage.IsOnSemestersPage());

        // Verify the semester appears in the list
        Assert.True(semestersPage.IsSemesterVisible(semesterName));

        // Verify semester count increased
        var finalCount = semestersPage.GetSemesterCount();
        Assert.True(finalCount > initialCount);

        // Check for success message (if displayed)
        var successMessage = semestersPage.GetSuccessMessage();
        if (!string.IsNullOrEmpty(successMessage))
        {
            Assert.Contains("success", successMessage.ToLowerInvariant());
        }
    }

    [Fact]
    public void Admin_Should_See_Create_Semester_Button()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // Act & Assert - Verify admin can see the create button
        Assert.True(semestersPage.IsOnSemestersPage());
        Assert.True(semestersPage.CanSeeCreateButton());
    }

    [Fact]
    public void Admin_Should_Be_Able_To_Cancel_Semester_Creation()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var initialCount = semestersPage.GetSemesterCount();

        // Act - Start creating semester but cancel
        semestersPage.ClickCreateSemester();
        // semestersPage.IsCreateFormVisible().Should().BeTrue("Create form should be visible");

        // Fill some data
        semestersPage.FillSemesterForm(
            name: "Test Cancel Semester",
            code: "CANCEL",
            startDate: DateTime.Parse("2025-01-01"),
            endDate: DateTime.Parse("2025-05-01"),
            regStartDate: DateTime.Parse("2024-11-01"),
            regEndDate: DateTime.Parse("2024-12-01"),
            isActive: true
        );

        // Cancel instead of saving
        semestersPage.CancelCreate();

        // Assert - Verify no semester was created
    WaitForPageLoad();
    WaitUntil(d => d.PageSource.Contains("Create New Semester") || !d.Url.Contains("/semesters/create"));

        Assert.True(semestersPage.IsOnSemestersPage());
        Assert.False(semestersPage.IsSemesterVisible("Test Cancel Semester"));

        var finalCount = semestersPage.GetSemesterCount();
        Assert.Equal(initialCount, finalCount);
    }

    [Fact]
    public void Admin_Should_Create_Multiple_Semesters_With_Different_Terms()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var initialCount = semestersPage.GetSemesterCount();
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var uniqueSuffix = DateTime.Now.Ticks.ToString()[^8..];
        var currentYear = DateTime.Now.Year;

        // Define different semester types
        var semesters = new[]
        {
            new { Name = $"Spring {currentYear} Test {timestamp}", Code = $"SP{uniqueSuffix}", Start = $"01/15/{currentYear}", End = $"05/15/{currentYear}", RegStart = $"11/01/{currentYear-1}", RegEnd = $"01/01/{currentYear}" },
            new { Name = $"Summer {currentYear} Test {timestamp}", Code = $"SU{uniqueSuffix}", Start = $"06/01/{currentYear}", End = $"08/15/{currentYear}", RegStart = $"03/01/{currentYear}", RegEnd = $"05/15/{currentYear}" },
            new { Name = $"Fall {currentYear} Test {timestamp}", Code = $"FA{uniqueSuffix}", Start = $"08/20/{currentYear}", End = $"12/20/{currentYear}", RegStart = $"05/01/{currentYear}", RegEnd = $"08/01/{currentYear}" }
        };

        // Act - Create each semester
        foreach (var semester in semesters)
        {
            semestersPage.ClickCreateSemester();
            // semestersPage.IsCreateFormVisible().Should().BeTrue($"Create form should be visible for {semester.Name}");

            semestersPage.FillSemesterForm(
                name: semester.Name,
                code: semester.Code,
                startDate: DateTime.Parse(semester.Start),
                endDate: DateTime.Parse(semester.End),
                regStartDate: DateTime.Parse(semester.RegStart),
                regEndDate: DateTime.Parse(semester.RegEnd),
                isActive: true
            );

            semestersPage.SaveSemester();
            WaitForPageLoad();
            WaitUntil(d => d.PageSource.Contains(semester.Name) || semestersPage.IsErrorDisplayed(), 15, 300, $"Semester '{semester.Name}' did not finish saving");

            if (semestersPage.IsErrorDisplayed())
            {
                var errorMessage = semestersPage.GetErrorMessage();
                semestersPage.CancelCreate();
                throw new Exception($"Semester creation failed for '{semester.Name}' ({semester.Code}): {errorMessage}");
            }

            Assert.True(semestersPage.IsSemesterVisible(semester.Name));
        }

        // Assert - Verify all semesters were created
        var finalCount = semestersPage.GetSemesterCount();
        Assert.True(finalCount > initialCount + semesters.Length - 1);
    }

    [Fact]
    public void Admin_Should_Create_Semester_With_Test_IDs()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // Get initial semester count
        var initialCount = semestersPage.GetSemesterCount();

        // Generate unique semester data
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Test Semester {timestamp}";
        var semesterCode = $"TS{timestamp.Substring(8)}";

        // Act - Create new semester using test IDs
        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        // Verify modal is open
        // semestersPage.IsCreateFormVisible().Should().BeTrue("Create semester modal should be visible");
        // semestersPage.GetModalTitle().Should().Be("Create New Semester");

        // Fill semester form
        semestersPage.FillSemesterForm(
            name: semesterName,
            code: semesterCode,
            startDate: new DateTime(2025, 8, 25),
            endDate: new DateTime(2025, 12, 15),
            regStartDate: new DateTime(2025, 7, 1),
            regEndDate: new DateTime(2025, 8, 20),
            isActive: true
        );

    semestersPage.SaveSemester();
    WaitForPageLoad();
    WaitUntil(d => d.PageSource.Contains(semesterName) || semestersPage.IsErrorDisplayed());

        // Check if there was an error during creation
        if (semestersPage.IsErrorDisplayed())
        {
            var errorMessage = semestersPage.GetErrorMessage();
            
            // Cancel out of the modal and fail the test with a descriptive message
            semestersPage.CancelCreate();
            throw new Exception($"Semester creation failed: {errorMessage}");
        }

        // Assert - Verify semester was created
        Assert.True(semestersPage.IsSemesterVisible(semesterName));
        
        var finalCount = semestersPage.GetSemesterCount();
        Assert.True(finalCount > initialCount);
    }

    [Fact]
    public void Admin_Should_Cancel_Semester_Creation_Using_Test_IDs()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var initialCount = semestersPage.GetSemesterCount();

        // Act - Start creating semester but cancel
        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        // Fill some data
        semestersPage.FillSemesterForm(
            name: "Cancel Test",
            code: "CANCEL",
            startDate: DateTime.Now.AddMonths(1),
            endDate: DateTime.Now.AddMonths(4),
            regStartDate: DateTime.Now,
            regEndDate: DateTime.Now.AddDays(20)
        );
        
        // Cancel instead of saving
        semestersPage.CancelCreate();

        // Assert - Verify no semester was created
        Assert.False(semestersPage.IsSemesterVisible("Cancel Test"));
        
        var finalCount = semestersPage.GetSemesterCount();
        Assert.Equal(initialCount, finalCount);
    }

    [Fact]
    public void Admin_Should_Validate_Semester_Date_Logic()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // Act - Try to create semester with invalid dates
        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        // Fill with invalid date range (end before start)
        semestersPage.FillSemesterForm(
            name: "Invalid Dates Test",
            code: "INVALID",
            startDate: DateTime.Now.AddMonths(3), // Start later
            endDate: DateTime.Now.AddMonths(1),   // End earlier (invalid)
            regStartDate: DateTime.Now,
            regEndDate: DateTime.Now.AddDays(20)
        );
        
    semestersPage.SaveSemester();
    WaitUntil(d => semestersPage.IsErrorDisplayed());

        // Assert - Should show error and stay on form
        Assert.True(semestersPage.IsErrorDisplayed());
        // semestersPage.IsCreateFormVisible().Should().BeTrue("Should remain on create form after validation error");
    }

    [Fact]
    public void Admin_Should_Edit_Existing_Semester()
    {
        // Arrange - Login as admin and navigate to semesters
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // First create a semester to edit
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var originalName = $"Edit Test {timestamp}";
        var updatedName = $"Updated Test {timestamp}";

        semestersPage.ClickCreateSemester();
        // semestersPage.WaitForModalToOpen();
        
        semestersPage.FillSemesterForm(
            name: originalName,
            code: $"EDIT2025{timestamp.Substring(8)}",
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25)
        );
        
    semestersPage.SaveSemester();
    WaitUntil(d => semestersPage.IsSemesterVisible(originalName) || semestersPage.IsErrorDisplayed());
        
        // Verify it was created
        Assert.True(semestersPage.IsSemesterVisible(originalName));

        // Act - Edit the semester
        semestersPage.EditSemester(originalName);
        semestersPage.WaitForModalToOpen();
        
        // Verify edit modal opens
        // semestersPage.IsCreateFormVisible().Should().BeTrue("Edit form should be visible");
        Assert.Equal("Edit Semester", semestersPage.GetModalTitle());
        
        // Change the name
        semestersPage.FillSemesterForm(
            name: updatedName,
            code: $"UPDATED2025{timestamp.Substring(8)}",
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25)
        );
        
    semestersPage.SaveSemester();
    WaitUntil(d => semestersPage.IsSemesterVisible(updatedName) || semestersPage.IsErrorDisplayed());

        // Assert - Verify the semester was updated
        Assert.True(semestersPage.IsSemesterVisible(updatedName));
        Assert.False(semestersPage.IsSemesterVisible(originalName));
    }

    [Fact]
    public void Admin_Should_Access_Course_Management()
    {
        // Arrange - Login as admin
        LoginAsAdmin();

        // Act - Navigate to courses page
        var coursesLink = Driver.FindElement(By.LinkText("Courses"));
        coursesLink.Click();
        WaitForPageLoad();

        // Assert - Should be on courses page
        Assert.Contains("/courses", Driver.Url);
        Assert.Contains("course", Driver.PageSource, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Admin_Should_Create_Course_For_Semester()
    {
        // Arrange - Login as admin and create a semester first
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        // Create a semester for the course
        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Course Test Semester {timestamp}";
        var semesterCode = $"CTS{timestamp.Substring(8)}";

        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        semestersPage.FillSemesterForm(
            name: semesterName,
            code: semesterCode,
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25),
            isActive: true
        );

    semestersPage.SaveSemester();
    WaitUntil(d => semestersPage.IsSemesterVisible(semesterName) || semestersPage.IsErrorDisplayed());

        // Verify semester was created
        Assert.True(semestersPage.IsSemesterVisible(semesterName));

        // Navigate to courses page
        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();

        // Act - Create a course for the semester
        var courseName = $"Test Course {timestamp}";
        var courseCode = $"TC{timestamp.Substring(8)}";

        // Select the semester we just created
        coursesPage.SelectSemester(semesterName);
        
        // Click create course
        coursesPage.ClickCreateCourse();
        Assert.True(coursesPage.IsCreateFormVisible());

        var availableRooms = coursesPage.GetAvailableRooms();
        if (availableRooms.Count == 0)
        {
            coursesPage.CancelCreate();
            WaitUntil(d => !coursesPage.IsCreateFormVisible() || d.PageSource.Contains("error"));

            Driver.Navigate().GoToUrl($"{BaseUrl}/rooms");
            WaitForPageLoad();

            var fallbackRoomName = $"Auto Room {DateTime.Now:yyyyMMddHHmmss}";
            CreateTestRoom(fallbackRoomName, "Classroom", 20, "Auto-created for E2E courses");

            Driver.Navigate().GoToUrl($"{BaseUrl}/courses");
            WaitForPageLoad();
            coursesPage.SelectSemester(semesterName);

            coursesPage.ClickCreateCourse();
            Assert.True(coursesPage.IsCreateFormVisible());
            availableRooms = coursesPage.GetAvailableRooms();
        }

        Assert.NotEmpty(availableRooms);
        var selectedRoom = availableRooms.First();

        // Fill course form
        coursesPage.FillCourseForm(
            name: courseName,
            code: courseCode,
            ageGroup: "Children (5-12)",
            maxCapacity: 15,
            room: selectedRoom,
            fee: 50.00m,
            periodCode: "Period A",
            startTime: "09:00AM",
            endTime: "10:30AM",
            description: "A test course for E2E testing"
        );

    coursesPage.SaveCourse(waitForClose: false);
    WaitUntil(d => coursesPage.IsCourseVisible(courseName) || d.PageSource.Contains("error"));

        // Assert - Verify course was created
        Assert.True(coursesPage.IsCourseVisible(courseName));
    }

    [Fact]
    public void Admin_Should_Create_Multiple_Courses_For_Same_Semester()
    {
        // Arrange - Login as admin and create a semester
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Multi Course Semester {timestamp}";
        var semesterCode = $"MCS{timestamp.Substring(8)}";

        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        semestersPage.FillSemesterForm(
            name: semesterName,
            code: semesterCode,
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25),
            isActive: true
        );

        semestersPage.SaveSemester();
        WaitUntil(d => semestersPage.IsSemesterVisible(semesterName) || semestersPage.IsErrorDisplayed());

        // Navigate to courses page
        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();
        coursesPage.SelectSemester(semesterName);


        // Define multiple courses to create
        var courses = new[]
        {
            new { Name = $"Math Basics {timestamp}", Code = $"MATH{timestamp.Substring(10)}", AgeGroup = "Children (5-12)", Capacity = 12 },
            new { Name = $"Science Lab {timestamp}", Code = $"SCI{timestamp.Substring(10)}", AgeGroup = "Teens (13-17)", Capacity = 10 },
            new { Name = $"Art Workshop {timestamp}", Code = $"ART{timestamp.Substring(10)}", AgeGroup = "All Ages", Capacity = 20 }
        };

        // Act - Create each course
        coursesPage.ClickCreateCourse();
        Assert.True(coursesPage.IsCreateFormVisible());

        var availableRooms = coursesPage.GetAvailableRooms();
        if (availableRooms.Count == 0)
        {
            coursesPage.CancelCreate();
            WaitUntil(d => !coursesPage.IsCreateFormVisible() || d.PageSource.Contains("error"));

            Driver.Navigate().GoToUrl($"{BaseUrl}/rooms");
            WaitForPageLoad();

            var fallbackRoomName = $"Auto Room {DateTime.Now:yyyyMMddHHmmss}";
            CreateTestRoom(fallbackRoomName, "Classroom", 20, "Auto-created for E2E courses");

            Driver.Navigate().GoToUrl($"{BaseUrl}/courses");
            WaitForPageLoad();
            coursesPage.SelectSemester(semesterName);

            coursesPage.ClickCreateCourse();
            Assert.True(coursesPage.IsCreateFormVisible());
            availableRooms = coursesPage.GetAvailableRooms();
        }

        Assert.NotEmpty(availableRooms);

        foreach (var course in courses)
        {
            coursesPage.ClickCreateCourse();
            Assert.True(coursesPage.IsCreateFormVisible());

            var selectedRoom = availableRooms[Array.IndexOf(courses, course) % availableRooms.Count];

            coursesPage.FillCourseForm(
                name: course.Name,
                code: course.Code,
                ageGroup: course.AgeGroup,
                maxCapacity: course.Capacity,
                room: selectedRoom,
                fee: 25.00m
            );

            coursesPage.SaveCourse();
            WaitUntil(d => coursesPage.IsCourseVisible(course.Name) || d.PageSource.Contains("error"));

            // Verify each course was created
            Assert.True(coursesPage.IsCourseVisible(course.Name));
        }

        // Assert - Verify all courses were created (visibility checks above)
    }

    [Fact]
    public void Admin_Should_Cancel_Course_Creation()
    {
        // Arrange - Login as admin and navigate to courses
        LoginAsAdmin();
        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();

        // Ensure we have a semester to work with
        var availableSemesters = coursesPage.GetAvailableSemesters();
        if (availableSemesters.Count > 0)
        {
            coursesPage.SelectSemester(availableSemesters.First());
        }
        WaitUntil(d => coursesPage.GetCourseCount() >= 0 || d.PageSource.Contains("error"), 10);
        var cancelCourseName = $"Cancel Test Course {DateTime.Now:yyyyMMddHHmmss}";

        // Act - Start creating course but cancel
        coursesPage.ClickCreateCourse();
        Assert.True(coursesPage.IsCreateFormVisible());

        // Fill some data
        coursesPage.FillCourseForm(
            name: cancelCourseName,
            code: "CANCEL",
            ageGroup: "Children (5-12)",
            maxCapacity: 10
        );

        // Cancel instead of saving
        coursesPage.CancelCreate();

        // Assert - Verify no course was created
        WaitForPageLoad();
        WaitUntil(d => !coursesPage.IsCreateFormVisible() || d.PageSource.Contains("error"));
        if (availableSemesters.Count > 0)
        {
            coursesPage.SelectSemester(availableSemesters.First());
        }

        Assert.False(coursesPage.IsCourseVisible(cancelCourseName));
    }

    [Fact]
    public void Admin_Should_Create_Course_With_All_Details()
    {
        // Arrange - Login as admin and create a semester
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Detailed Course Semester {timestamp}";
        var semesterCode = $"DCS{timestamp.Substring(8)}";

        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        
        semestersPage.FillSemesterForm(
            name: semesterName,
            code: semesterCode,
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25),
            isActive: true
        );

    semestersPage.SaveSemester();
    WaitUntil(d => semestersPage.IsSemesterVisible(semesterName) || semestersPage.IsErrorDisplayed());

        // Navigate to courses and create detailed course
        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();
        coursesPage.SelectSemester(semesterName);

        // Act - Create course with all possible details
        var courseName = $"Advanced Programming {timestamp}";
        var courseCode = $"PROG{timestamp.Substring(8)}";

        coursesPage.ClickCreateCourse();
        Assert.True(coursesPage.IsCreateFormVisible());

        // Verify rooms are available in dropdown while modal is open
        var availableRooms = coursesPage.GetAvailableRooms();
        Assert.NotEmpty(availableRooms);

        var selectedRoom = availableRooms.FirstOrDefault(room =>
            room.Contains("Classroom B", StringComparison.OrdinalIgnoreCase) && room.Contains("20"))
            ?? availableRooms.First();

        coursesPage.FillCourseForm(
            name: courseName,
            code: courseCode,
            ageGroup: "Teens (13-17)",
            maxCapacity: 12,
            room: selectedRoom,
            fee: 150.00m,
            periodCode: "Morning Block",
            startTime: "10:00AM",
            endTime: "11:30AM",
            description: "An advanced programming course covering modern software development practices and tools."
        );

    coursesPage.SaveCourse(waitForClose: false);
    WaitUntil(d => coursesPage.IsCourseVisible(courseName) || d.PageSource.Contains("error"));

        // Assert - Verify course was created with all details
        Assert.True(coursesPage.IsCourseVisible(courseName));
        
        // Verify course appears in the list with basic info
        Assert.Contains(courseCode, Driver.PageSource);
        Assert.Contains("$150.00", Driver.PageSource);
    }

    [Fact]
    public void Admin_Should_Validate_Required_Course_Fields()
    {
        // Arrange - Login as admin and navigate to courses
        LoginAsAdmin();
        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();

        // Ensure we have a semester to work with
        var availableSemesters = coursesPage.GetAvailableSemesters();
        if (availableSemesters.Count > 0)
        {
            coursesPage.SelectSemester(availableSemesters.First());
        }

        // Act - Try to create course without required fields
        coursesPage.ClickCreateCourse();
        Assert.True(coursesPage.IsCreateFormVisible());

        // Try to save without filling required fields
        coursesPage.SaveCourse(waitForClose: false);
        
        // Wait for validation error/message to appear
        WaitUntil(d => coursesPage.IsErrorDisplayed() || d.PageSource.Contains("required"), 15);

        // Assert - Should show validation error and stay on form
        // Note: This depends on how the frontend handles validation
        Assert.True(coursesPage.IsCreateFormVisible());
    }

    [Fact]
    public void Admin_Should_View_Course_Details_Page()
    {
        LoginAsAdmin();
        var semestersPage = new SemestersPage(Driver);
        semestersPage.NavigateToSemesters();

        var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var semesterName = $"Course Details Semester {timestamp}";
        var courseName = $"Details Course {timestamp}";
        var courseCode = $"DET{timestamp.Substring(8)}";
        var description = "Course used to verify the course details page.";

        semestersPage.ClickCreateSemester();
        semestersPage.WaitForModalToOpen();
        semestersPage.FillSemesterForm(
            name: semesterName,
            code: $"CDS{timestamp.Substring(8)}",
            startDate: new DateTime(2025, 9, 1),
            endDate: new DateTime(2025, 12, 20),
            regStartDate: new DateTime(2025, 7, 15),
            regEndDate: new DateTime(2025, 8, 25),
            isActive: true
        );
        semestersPage.SaveSemester();
        WaitUntil(d => semestersPage.IsSemesterVisible(semesterName) || semestersPage.IsErrorDisplayed());

        var coursesPage = new CoursesPage(Driver);
        coursesPage.NavigateToCourses();
        coursesPage.SelectSemester(semesterName);
        coursesPage.CreateCourse(courseName, courseCode, "All Ages", 12, 75.00m, "MW 10:00", description);

        coursesPage.OpenCourseDetails(courseName);

        Assert.Matches(@"/courses/[0-9a-fA-F-]{36}$", Driver.Url);
        Assert.Equal(courseName, coursesPage.GetCourseDetailsText("course-details-name"));
        Assert.Equal(courseCode, coursesPage.GetCourseDetailsText("course-details-code"));
        Assert.Equal(description, coursesPage.GetCourseDetailsText("course-details-description"));
        Assert.Contains("$75.00", coursesPage.GetCourseDetailsText("course-details-fee"));
        Assert.Contains("0 / 12", coursesPage.GetCourseDetailsText("course-details-enrollment"));

        coursesPage.ClickBackToCourses();
        Assert.True(coursesPage.IsOnCoursesPage());
    }

    #region Helper Methods

    private void LoginAsAdmin()
    {
    NavigateToHome();
    WaitForPageLoad();
    WaitForUrlContains("/login");

        var loginPage = new LoginPage(Driver);
        var username = Configuration["TestCredentials:AdminUser:Username"] ?? "admin1";
        var password = Configuration["TestCredentials:AdminUser:Password"] ?? "AdminPass123!";
        
    loginPage.Login(username, password);
    WaitForPageLoad();
    WaitUntil(d => !d.Url.Contains("/login", StringComparison.OrdinalIgnoreCase) && new HomePage(d).IsLoggedIn(), 20);

        var homePage = new HomePage(Driver);
        Assert.True(homePage.IsLoggedIn());
    }

    private void VerifyCanAccessPage(string linkText, string expectedUrlPart)
    {
        // Navigate back to home
        Driver.Navigate().GoToUrl(BaseUrl);
        WaitForPageLoad();

        // Click the link
        var link = Driver.FindElement(By.LinkText(linkText));
        link.Click();
        WaitForPageLoad();

        // Verify navigation
        Assert.Contains(expectedUrlPart, Driver.Url);
    }

    #region Room Management Tests

    [Fact]
    public void Admin_Should_Access_Room_Management()
    {
        // Arrange
        LoginAsAdmin();

        // Act - Navigate to rooms page
        var roomsLink = Driver.FindElement(By.CssSelector("[data-nav-item='rooms']"));
        roomsLink.Click();
        WaitForPageLoad();

        // Assert - Should be on rooms page
        Assert.Contains("/rooms", Driver.Url);
        Assert.Contains("Room Management", Driver.PageSource);
    }

    [Fact]
    public void Admin_Should_See_Create_Room_Button()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        // Act & Assert - Should see create button
        var createButton = WaitForCreateRoomButton();
        Assert.NotNull(createButton);
        Assert.Contains("Create", createButton.Text);
    }

    [Fact]
    [Trait("Suite", "SaaSCompatibility")]
    public void Admin_Should_Create_New_Room_Successfully()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        var uniqueName = $"Test Room {DateTime.Now:yyyyMMddHHmmss}";

        // Act - Create a new room
        var createButton = WaitForCreateRoomButton();
        ClickWithOverlayFallback(createButton);
    WaitForPageLoad();
    WaitUntil(d => d.FindElements(By.Id("room-name-input")).Any());

        // Fill in room details
        var nameInput = Driver.FindElement(By.Id("room-name-input"));
        nameInput.SendKeys(uniqueName);

        var typeSelect = Driver.FindElement(By.Id("room-type-select"));
        typeSelect.SendKeys("Lab");

        var capacityInput = Driver.FindElement(By.Id("room-capacity-input"));
        capacityInput.Clear();
        capacityInput.SendKeys("25");

        var notesInput = Driver.FindElement(By.Id("room-notes-input"));
        notesInput.SendKeys("E2E test room for lab activities");

        // Submit the form
        var saveButton = Driver.FindElement(By.Id("save-room-btn"));
        ClickWithOverlayFallback(saveButton);
    WaitForPageLoad();
    WaitUntil(d => d.PageSource.Contains(uniqueName));

        // Assert - Room should be created and visible
        Assert.Contains(uniqueName, Driver.PageSource);
        Assert.Contains("Lab", Driver.PageSource);
        Assert.Contains("25", Driver.PageSource);
    }

    [Fact]
    public void Admin_Should_Be_Able_To_Cancel_Room_Creation()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        // Act - Open create modal and cancel
        var createButton = WaitForCreateRoomButton();
    createButton.Click();
    WaitForPageLoad();
    WaitUntil(d => d.FindElements(By.Id("room-name-input")).Any());

        // Fill in partial data
        var nameInput = Driver.FindElement(By.Id("room-name-input"));
        nameInput.SendKeys("Cancelled Room");

        // Cancel
        var cancelButton = Driver.FindElement(By.Id("cancel-room-btn"));
        cancelButton.Click();
        WaitForPageLoad();

        // Assert - Modal should close and room should not be created
        Assert.DoesNotContain("Cancelled Room", Driver.PageSource);
        
        // Modal should be closed
        Assert.Throws<NoSuchElementException>(() => 
            Driver.FindElement(By.Id("room-modal")));
    }

    [Fact]
    public void Admin_Should_Edit_Existing_Room()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        // First create a room to edit
        var uniqueName = $"Edit Test Room {DateTime.Now:yyyyMMddHHmmss}";
        CreateTestRoom(uniqueName, "Classroom", 20, "Original notes");

        // Act - Edit the room
        var editButtons = Driver.FindElements(By.CssSelector("[id^='edit-room-']"));
        if (editButtons.Count > 0)
        {
            editButtons[0].Click();
            WaitForPageLoad();
            WaitUntil(d => d.FindElements(By.Id("room-name-input")).Any());

            // Update room details
            var nameInput = Driver.FindElement(By.Id("room-name-input"));
            nameInput.Clear();
            nameInput.SendKeys($"{uniqueName} EDITED");

            var capacityInput = Driver.FindElement(By.Id("room-capacity-input"));
            capacityInput.Clear();
            capacityInput.SendKeys("30");

            var notesInput = Driver.FindElement(By.Id("room-notes-input"));
            notesInput.Clear();
            notesInput.SendKeys("Updated notes for edited room");

            // Submit changes
            var saveButton = Driver.FindElement(By.Id("save-room-btn"));
            saveButton.Click();
            WaitForPageLoad();
            WaitUntil(d => d.PageSource.Contains("EDITED"));

            // Assert - Changes should be reflected
            Assert.Contains($"{uniqueName} EDITED", Driver.PageSource);
            Assert.Contains("30", Driver.PageSource);
        }
    }

    [Fact]
    public void Admin_Should_Validate_Required_Room_Fields()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        // Act - Try to create room without required fields
        var createButton = WaitForCreateRoomButton();
    createButton.Click();
    WaitForPageLoad();
    WaitUntil(d => d.FindElements(By.Id("room-name-input")).Any());

        // Try to submit without filling required fields
        var saveButton = Driver.FindElement(By.Id("save-room-btn"));
    saveButton.Click();
    WaitUntil(d => d.PageSource.Contains("required") || d.PageSource.Contains("Name") || d.PageSource.Contains("Capacity"));

        // Assert - Should show validation errors (browser validation or custom)
        var nameInput = Driver.FindElement(By.Id("room-name-input"));
        Assert.NotNull(nameInput.GetDomAttribute("required"));

        var capacityInput = Driver.FindElement(By.Id("room-capacity-input"));
        Assert.NotNull(capacityInput.GetDomAttribute("required"));
    }

    [Fact]
    public void Admin_Should_Create_Room_With_Different_Types()
    {
        // Arrange
        LoginAsAdmin();
        NavigateToRoomsPage();

        var roomTypes = new[] { "Classroom", "Lab", "Auditorium", "Library", "Gym", "Workshop", "Other" };
        
        foreach (var roomType in roomTypes.Take(3)) // Test first 3 to keep test reasonable
        {
            var uniqueName = $"{roomType} {DateTime.Now:yyyyMMddHHmmss}";

            // Act - Create room with specific type
            CreateTestRoom(uniqueName, roomType, 25, $"Test {roomType.ToLower()}");

            // Assert - Room should appear with correct type
            Assert.Contains(uniqueName, Driver.PageSource);
            Assert.Contains(roomType, Driver.PageSource);
        }
    }

    private void CreateTestRoom(string name, string roomType, int capacity, string notes)
    {
        var createButton = WaitForCreateRoomButton();
        ClickWithOverlayFallback(createButton);
    WaitForPageLoad();
    WaitUntil(d => d.FindElements(By.Id("room-name-input")).Any());

        var nameInput = Driver.FindElement(By.Id("room-name-input"));
        nameInput.SendKeys(name);

        var typeSelect = Driver.FindElement(By.Id("room-type-select"));
        typeSelect.SendKeys(roomType);

        var capacityInput = Driver.FindElement(By.Id("room-capacity-input"));
        capacityInput.Clear();
        capacityInput.SendKeys(capacity.ToString());

        if (!string.IsNullOrEmpty(notes))
        {
            var notesInput = Driver.FindElement(By.Id("room-notes-input"));
            notesInput.SendKeys(notes);
        }

        var saveButton = Driver.FindElement(By.Id("save-room-btn"));
        ClickWithOverlayFallback(saveButton);
    WaitForPageLoad();
    WaitUntil(d => d.PageSource.Contains(name));
    }

    private void NavigateToRoomsPage()
    {
        var roomsPage = new RoomsPage(Driver);
        roomsPage.NavigateToRooms(BaseUrl);
        WaitForUrlContains("/rooms");
    }

    private IWebElement WaitForCreateRoomButton()
    {
        WaitUntil(d =>
            d.FindElements(By.Id("create-room-btn")).Any(e => e.Displayed) ||
            d.FindElements(By.Id("create-first-room-btn")).Any(e => e.Displayed),
            timeoutSeconds: 15,
            failureMessage: "Create room button was not visible in time");

        return Driver.FindElements(By.Id("create-room-btn")).FirstOrDefault(e => e.Displayed)
            ?? Driver.FindElements(By.Id("create-first-room-btn")).First(e => e.Displayed);
    }

    private void ClickWithOverlayFallback(IWebElement element)
    {
        try
        {
            element.Click();
        }
        catch (ElementClickInterceptedException)
        {
            try
            {
                WaitUntil(d => !d.FindElements(By.CssSelector("nextjs-portal")).Any(portal => portal.Displayed), 5, 200);
            }
            catch
            {
            }

            ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].scrollIntoView({block:'center'});", element);
            ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].click();", element);
        }
    }

    #endregion

    #endregion
}
