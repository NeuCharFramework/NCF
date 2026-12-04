using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Models.Tests
{
    [TestClass()]
    public class AdminUserInfoTests
    {
        [TestMethod()]
        public void GetSHA512PasswordTest()
        {
            var userName = "JeffreySU";
            var pwd = "JeffreySu@Pwd";
            var salt = "SenparcSALTmustGreaterThan16digit";
            Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.PasswordSaltToken = "1234567890";

            var adminUserInfo = new AdminUserInfo(new CreateOrUpdate_AdminUserInfoDto
            {
                UserName = userName,
                Password = pwd,
                RealName = "Jeffrey",
                Phone = "4000318816",
                Note = "TestAccount"
            });

            //use PasswordSaltToken
            var result = adminUserInfo.GetSHA512Password(pwd, salt, true);
            Console.WriteLine(result);
            Assert.AreEqual("g016e97e8c9b281f8ab4a6cc9ecf04315c6c079df49", result);

            //notuse PasswordSaltToken
            result = adminUserInfo.GetSHA512Password(pwd, salt, false);
            Console.WriteLine(result);
            Assert.AreEqual("g01f53df7b515d060492e60174ead8560abbaf457aebfa5cc686454b8292a2b5b8b", result);


            Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.PasswordSaltToken = null;
            result = adminUserInfo.GetSHA512Password(pwd, salt, true);
            Console.WriteLine(result);
            Assert.AreEqual("A1BC21E701CF0C70995D3B5360F581D0", result);
        }

        [TestMethod]
        public void UpgradePasswordHash_AfterLegacyVerification_UsesArgon2id()
        {
            const string password = "JeffreySu@Pwd";
            var adminUserInfo = new AdminUserInfo(new CreateOrUpdate_AdminUserInfoDto
            {
                UserName = "password-upgrade-test",
                Password = password
            });
            var legacyHash = adminUserInfo.GetSHA512Password(
                password,
                adminUserInfo.PasswordSalt,
                false);
            typeof(AdminUserInfo).GetProperty(nameof(AdminUserInfo.Password))!
                .SetValue(adminUserInfo, legacyHash);

            Assert.IsTrue(adminUserInfo.CheckPassword(password, false));
            Assert.IsTrue(adminUserInfo.UpgradePasswordHash(password));

            Assert.IsTrue(NcfPasswordHasher.IsCurrentFormat(adminUserInfo.Password));
            Assert.IsTrue(adminUserInfo.CheckPassword(password));
            Assert.IsFalse(adminUserInfo.UpgradePasswordHash(password));
        }
    }
}
