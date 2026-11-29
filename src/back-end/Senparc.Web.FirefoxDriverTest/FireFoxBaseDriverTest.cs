/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: FireFoxBaseDriverTest.cs
    File description: Senparc.Web.FirefoxDriverTest related implementation

    Created by: Senparc - 20241028

    Modified by: Senparc - 20261127
    Change description: v0.0.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preivew.1 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenQA.Selenium;
using OpenQA.Selenium.Firefox;
using OpenQA.Selenium.Remote;
using System;
using System.Linq;
using System.Threading;

namespace Senparc.Web.FirefoxDriverTest
{
    /// <summary>
    /// ui自动化测试基类
    /// </summary>
    [TestClass]
    public class FireFoxBaseDriverTest
    {
        // In order to run the below test(s), 
        // please follow the instructions from https://github.com/mozilla/geckodriver/releases
        // to install Firefox WebDriver.

        protected /*RemoteWebDriver*/ RemoteWebDriver _driver;

        /// <summary>
        /// 截图路径
        /// </summary>
        private string screenShotPath;//"F:\\auto-test\\ncf";

        /// <summary>
        /// 步骤
        /// </summary>
        private int step = 0;

        /// <summary>
        /// NCF项目地址
        /// </summary>
        const string webSite = "https://localhost:5001/Admin/Login";

        [TestInitialize]
        public virtual void EdgeDriverInitialize()
        {
            // Initialize firefox driver 
            System.Text.CodePagesEncodingProvider.Instance.GetEncoding(437);
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);//注册编码
            var options = new FirefoxOptions
            {
                PageLoadStrategy = PageLoadStrategy.Normal,
                AcceptInsecureCertificates = true//忽略ssl警告
            };
            screenShotPath = System.IO.Path.Combine(Environment.CurrentDirectory, "screenShot\\", DateTime.Now.ToString("yyyy年MM月dd日HH时mm分"));
            if (!System.IO.Directory.Exists(screenShotPath))
            {
                System.IO.Directory.CreateDirectory(screenShotPath);
            }
            _driver = new RemoteWebDriver /*new FirefoxDriver*/(options);
            loadPage();
        }

        /// <summary>
        /// 初始化页面
        /// </summary>
        private void loadPage() => _driver.Url = webSite;

        /// <summary>
        /// 测试
        /// </summary>
        [TestMethod]
        public void VerifyPageTitle()
        {
            captureScreenShot("登录页面");
            Assert.AreEqual("登录 NCF 管理后台", _driver.Title);
        }

        /// <summary>
        /// 验证登录逻辑
        /// </summary>
        [TestMethod]
        public void VerifyLoginModule()
        {
            _verifyLogin();
        }

        /// <summary>
        /// 验证登录逻辑
        /// </summary>
        public void _verifyLogin()
        {
            string userName = "NCFAISys";//登录名
            string pwd = "fa41658ca004419c";//登陆密码
            IWebElement loginInput = _driver.FindElementByCssSelector("div.el-form-item:nth-child(1) > div:nth-child(1) > div:nth-child(1) > input:nth-child(1)");//用户名输入框
            IWebElement pwdInput = _driver.FindElementByCssSelector("div.el-form-item:nth-child(2) > div:nth-child(1) > div:nth-child(1) > input:nth-child(1)");//密码输入框
            IWebElement loginBtn = _driver.FindElementByCssSelector(".el-button");//登录按钮
            loginInput.SendKeys(userName);
            pwdInput.SendKeys(pwd);
            captureScreenShot();
            loginBtn.Click();//登录按钮click事件
            captureScreenShot();
            Assert.AreEqual("管理员后台首页", _driver.Title);
        }

        [TestCleanup]
        public void EdgeDriverCleanup()
        {
            _driver.Quit();
        }

        /// <summary>
        /// Captures a screenshot for the current browser step and stores it with an incrementing file name.
        /// </summary>
        /// <param name="stepName">An optional label appended to the screenshot file name.</param>
        protected void captureScreenShot(string stepName = "")
        {
            Screenshot screenShot = _driver.GetScreenshot();
            Interlocked.Increment(ref step);
            screenShot.SaveAsFile(string.Concat(screenShotPath, "\\step_", step, '_', stepName, ".png")/*, ScreenshotImageFormat.Png*/);
        }
    }
}
