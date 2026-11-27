using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace StudentRegistrar.E2E.Tests.Pages;

public sealed class EducatorsPage
{
    private readonly IWebDriver _driver;
    private readonly WebDriverWait _wait;

    public EducatorsPage(IWebDriver driver)
    {
        _driver = driver;
        _wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));
        _wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));
    }

    public void NavigateToEducators(string baseUrl)
    {
        // Prefer client-side navigation via the nav link so the in-memory Keycloak
        // session is preserved. A full-page reload on localhost drops the session
        // (Keycloak init does not use `check-sso` there), which hides the admin-only
        // "Add Educator" action.
        var navLink = _driver.FindElements(By.CssSelector("[data-testid='nav-educators']")).FirstOrDefault(e => e.Displayed);
        if (navLink != null)
        {
            Click(navLink);
            _wait.Until(d => d.Url.Contains("/educators", StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            _driver.Navigate().GoToUrl($"{baseUrl.TrimEnd('/')}/educators");
        }

        WaitForPageLoad();
    }

    public void CreateEducator(string firstName, string lastName, string email, string phone, string department, string bio)
    {
        InviteEducator(firstName, lastName, email, phone, department, bio);
    }

    public EducatorInviteCredentials InviteEducator(string firstName, string lastName, string email, string phone, string department, string bio)
    {
        Click(By.Id("add-educator-btn"));
        _wait.Until(d => d.FindElements(By.Id("educator-first-name-input")).Any());

        SetText(By.Id("educator-first-name-input"), firstName);
        SetText(By.Id("educator-last-name-input"), lastName);
        SetText(By.Id("educator-email-input"), email);
        SetText(By.Id("educator-phone-input"), phone);
        SetText(By.Id("educator-department-input"), department);
        SetText(By.Id("educator-bio-input"), bio);
        Click(By.Id("save-educator-btn"));

        var fullName = $"{firstName} {lastName}";
        _wait.Until(d => IsEducatorVisible(fullName));

        var username = _wait.Until(d => d.FindElement(By.CssSelector("[data-testid='educator-invite-username']"))).Text;
        var password = _wait.Until(d => d.FindElement(By.CssSelector("[data-testid='educator-invite-password']"))).Text;
        return new EducatorInviteCredentials(username, password);
    }

    public void AuthorizeExistingMemberAsEducator(string memberOptionText, string fullName, string department, string bio)
    {
        Click(By.Id("add-educator-btn"));
        var memberSelect = _wait.Until(d => d.FindElement(By.Id("educator-account-holder-select")));
        var select = new SelectElement(memberSelect);
        var option = select.Options.FirstOrDefault(o => o.Text.Contains(memberOptionText, StringComparison.OrdinalIgnoreCase))
            ?? throw new NoSuchElementException($"Could not find member option containing '{memberOptionText}'. Available: {string.Join(", ", select.Options.Select(o => o.Text))}");

        option.Click();
        SetText(By.Id("educator-department-input"), department);
        SetText(By.Id("educator-bio-input"), bio);
        Click(By.Id("save-educator-btn"));

        _wait.Until(d => IsEducatorVisible(fullName));
        _wait.Until(d => GetInviteMessage().Contains("authorized", StringComparison.OrdinalIgnoreCase));
    }

    public string GetInviteMessage()
    {
        return _wait.Until(d => d.FindElement(By.CssSelector("[data-testid='educator-invite-message']"))).Text;
    }

    public bool HasTemporaryCredentials()
    {
        return _driver.FindElements(By.CssSelector("[data-testid='educator-invite-username'], [data-testid='educator-invite-password']"))
            .Any(e => e.Displayed);
    }

    public bool IsEducatorVisible(string fullName)
    {
        return _driver.FindElements(By.CssSelector("[data-testid^='educator-']"))
            .Any(e => e.Text.Contains(fullName, StringComparison.OrdinalIgnoreCase));
    }

    private void WaitForPageLoad()
    {
        _wait.Until(driver => string.Equals(
            ((IJavaScriptExecutor)driver).ExecuteScript("return document.readyState")?.ToString(),
            "complete",
            StringComparison.OrdinalIgnoreCase));
        _wait.Until(d => d.FindElements(By.Id("add-educator-btn")).Any()
            || d.PageSource.Contains("Educators", StringComparison.OrdinalIgnoreCase));
    }

    private void SetText(By locator, string value)
    {
        var element = _wait.Until(d => d.FindElement(locator));
        element.Clear();
        element.SendKeys(value);
    }

    private void Click(By locator)
    {
        var element = _wait.Until(d => d.FindElement(locator));
        Click(element);
    }

    private void Click(IWebElement element)
    {
        try
        {
            ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].scrollIntoView({block: 'center', inline: 'nearest'});", element);
            element.Click();
        }
        catch (ElementClickInterceptedException)
        {
            ((IJavaScriptExecutor)_driver).ExecuteScript("arguments[0].click();", element);
        }
    }

public sealed record EducatorInviteCredentials(string Username, string TemporaryPassword);
}
