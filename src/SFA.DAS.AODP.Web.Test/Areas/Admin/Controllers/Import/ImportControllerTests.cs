using AutoFixture;
using AutoFixture.AutoMoq;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;
using SFA.DAS.Aodp.Domain.Files;
using SFA.DAS.AODP.Application;
using SFA.DAS.AODP.Application.Commands.Import;
using SFA.DAS.AODP.Application.Queries.Import;
using SFA.DAS.AODP.Application.Services.Files;
using SFA.DAS.AODP.Infrastructure.File;
using SFA.DAS.AODP.Models.Settings;
using SFA.DAS.AODP.Web.Areas.Admin.Controllers;
using SFA.DAS.AODP.Web.Areas.Admin.Models;
using SFA.DAS.AODP.Web.Areas.Admin.Storage;
using SFA.DAS.AODP.Web.Constants;
using SFA.DAS.AODP.Web.Enums;
using SFA.DAS.AODP.Web.Helpers.User;
using SFA.DAS.AODP.Web.Models.Import;

namespace SFA.DAS.AODP.Web.Test.Controllers;

public class ImportControllerTests
{
    private readonly IFixture _fixture;
    private readonly Mock<ILogger<ImportController>> _loggerMock;
    private readonly Mock<IMediator> _mediatorMock;
    private readonly Mock<IUserHelperService> _userHelpService;
    private readonly Mock<IFileService> _fileService;
    private readonly ImportFileUploadSettings _uploadSettings;
    private readonly ImportController _controller;

    public ImportControllerTests()
    {
        _fixture = new Fixture().Customize(new AutoMoqCustomization());

        _loggerMock = _fixture.Freeze<Mock<ILogger<ImportController>>>();
        _mediatorMock = _fixture.Freeze<Mock<IMediator>>();
        _userHelpService = _fixture.Freeze<Mock<IUserHelperService>>();
        _fileService = _fixture.Freeze<Mock<IFileService>>();

        _uploadSettings = new ImportFileUploadSettings
        {
            MaxPldnsUploadSizeInMB = 10,
            MaxDefundingListUploadSizeInMB = 10
        };


        _controller = new ImportController(
            _loggerMock.Object,
            _mediatorMock.Object,
            _userHelpService.Object,
            _fileService.Object,
            _uploadSettings);

        _controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(),
            Mock.Of<ITempDataProvider>());
    }

    [Fact]
    public void Index_ReturnsViewResult()
    {
        // Arrange 

        // Act
        var result = _controller.Index();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<ImportRequestViewModel>(viewResult.ViewData.Model);
    }

    [Fact]
    public void SelectImport_ReturnsViewResult()
    {
        // Arrange
        var viewModel = _fixture.Create<ImportRequestViewModel>();

        // Act
        var result = _controller.SelectImport(viewModel);

        // Assert
        var viewResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("ConfirmImportSelection", viewResult.ActionName);
    }

    [Fact]
    public void ConfirmImportSelection_ReturnsViewResult()
    {
        // Arrange
        var viewModel = _fixture.Create<ImportRequestViewModel>();

        // Act
        var result = _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<ConfirmImportRequestViewModel>(viewResult.ViewData.Model);
    }

    [Fact]
    public async Task ConfirmImportSelection_ReturnsViewResult_WithRequestedStatus()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .Create();
        var queryResponse = _fixture.Create<BaseMediatrResponse<EmptyResponse>>();
        queryResponse.Success = true;
        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);
        _mediatorMock.Setup(m => m.Send(It.Is<RequestJobRunCommand>(i => i.JobName == JobNames.RegulatedQualifications.ToString()
                                                                            && i.UserName == userName), default))
                     .ReturnsAsync(queryResponse);

        var body = _fixture.Build<GetJobRunsQueryResponse>()
            .With(w => w.JobRuns, new List<JobRun>())
            .Create();

        var currentJobRuns = _fixture.Build<BaseMediatrResponse<GetJobRunsQueryResponse>>()
            .With(w => w.Value, body)
            .With(w => w.Success, true)
            .Create();

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunsQuery>(i => i.JobName == JobNames.RegulatedQualifications.ToString()), default))
                     .ReturnsAsync(currentJobRuns);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);
        var model = Assert.IsAssignableFrom<SubmitImportRequestViewModel>(viewResult.ViewData.Model);
        Assert.Equal(userName, model.UserName);
        Assert.Equal(viewModel.ImportType, model.ImportType);
        Assert.Equal(JobStatus.Requested.ToString(), model.Status);
    }

    [Fact]
    public async Task ConfirmImportSelection_ReturnsViewResult_JobsAlreadyRunning()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .Create();

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);


        var currentRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Running.ToString())
                                    .With(w => w.StartTime, DateTime.Now)
                                    .Create();

        var body = _fixture.Build<GetJobRunsQueryResponse>()
            .With(w => w.JobRuns, new List<JobRun>() { currentRun })
            .Create();

        var currentJobRuns = _fixture.Build<BaseMediatrResponse<GetJobRunsQueryResponse>>()
            .With(w => w.Value, body)
            .Create();

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunsQuery>(i => i.JobName == JobNames.RegulatedQualifications.ToString()), default))
                     .ReturnsAsync(currentJobRuns);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);
        var model = Assert.IsAssignableFrom<SubmitImportRequestViewModel>(viewResult.ViewData.Model);
        Assert.Equal(currentRun.User, model.UserName);
        Assert.Equal(viewModel.ImportType, model.ImportType);
        Assert.Equal(JobStatus.Requested.ToString(), model.Status);
    }

    [Fact]
    public async Task ConfirmImportSelection_Pldns_WhenScanNotConfirmedClean_BlocksJobCreation()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Pldns")
                            .Create();

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.Pldns, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal(nameof(ImportController.ConfirmImportSelection), viewResult.ViewName);
        Assert.False(_controller.ModelState.IsValid);

        _mediatorMock.Verify(m => m.Send(It.IsAny<RequestJobRunCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmImportSelection_Pldns_WhenScanConfirmedClean_CreatesJob()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Pldns")
                            .Create();

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.Pldns, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var queryResponse = _fixture.Create<BaseMediatrResponse<EmptyResponse>>();
        queryResponse.Success = true;
        _mediatorMock.Setup(m => m.Send(It.Is<RequestJobRunCommand>(i => i.JobName == JobNames.Pldns.ToString()
                                                                            && i.UserName == userName), default))
                     .ReturnsAsync(queryResponse);

        var body = _fixture.Build<GetJobRunsQueryResponse>()
            .With(w => w.JobRuns, new List<JobRun>())
            .Create();

        var currentJobRuns = _fixture.Build<BaseMediatrResponse<GetJobRunsQueryResponse>>()
            .With(w => w.Value, body)
            .With(w => w.Success, true)
            .Create();

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunsQuery>(i => i.JobName == JobNames.Pldns.ToString()), default))
                     .ReturnsAsync(currentJobRuns);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);

        _mediatorMock.Verify(m => m.Send(It.IsAny<RequestJobRunCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmImportSelection_FundedQualifications_WhenApprovedFundingNotConfirmedClean_BlocksJobCreation()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Funded Qualifications")
                            .Create();

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ApprovedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ArchivedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal(nameof(ImportController.ConfirmImportSelection), viewResult.ViewName);
        Assert.False(_controller.ModelState.IsValid);
        Assert.Contains(
            _controller.ModelState[string.Empty]!.Errors,
            e => e.ErrorMessage == string.Format(FileUploadErrorMessages.NoFundedFileReadyToImport, "approved funding"));

        _mediatorMock.Verify(m => m.Send(It.IsAny<RequestJobRunCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmImportSelection_FundedQualifications_WhenArchivedFundingNotConfirmedClean_BlocksJobCreation()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Funded Qualifications")
                            .Create();

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ApprovedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ArchivedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal(nameof(ImportController.ConfirmImportSelection), viewResult.ViewName);
        Assert.False(_controller.ModelState.IsValid);
        Assert.Contains(
            _controller.ModelState[string.Empty]!.Errors,
            e => e.ErrorMessage == string.Format(FileUploadErrorMessages.NoFundedFileReadyToImport, "archived funding"));

        _mediatorMock.Verify(m => m.Send(It.IsAny<RequestJobRunCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConfirmImportSelection_FundedQualifications_WhenBothConfirmedClean_CreatesJob()
    {
        // Arrange
        var viewModel = _fixture.Build<ConfirmImportRequestViewModel>()
                            .With(w => w.ImportType, "Funded Qualifications")
                            .Create();

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ApprovedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.ArchivedFunding, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var queryResponse = _fixture.Create<BaseMediatrResponse<EmptyResponse>>();
        queryResponse.Success = true;
        _mediatorMock.Setup(m => m.Send(It.Is<RequestJobRunCommand>(i => i.JobName == JobNames.FundedQualifications.ToString()
                                                                            && i.UserName == userName), default))
                     .ReturnsAsync(queryResponse);

        var body = _fixture.Build<GetJobRunsQueryResponse>()
            .With(w => w.JobRuns, new List<JobRun>())
            .Create();

        var currentJobRuns = _fixture.Build<BaseMediatrResponse<GetJobRunsQueryResponse>>()
            .With(w => w.Value, body)
            .With(w => w.Success, true)
            .Create();

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunsQuery>(i => i.JobName == JobNames.FundedQualifications.ToString()), default))
                     .ReturnsAsync(currentJobRuns);

        // Act
        var result = await _controller.ConfirmImportSelection(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);

        _mediatorMock.Verify(m => m.Send(It.IsAny<RequestJobRunCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void SubmitImportRequest_ReturnsViewResult()
    {
        // Arrange
        var viewModel = _fixture.Create<SubmitImportRequestViewModel>();

        // Act
        var result = _controller.SubmitImportRequest(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<SubmitImportRequestViewModel>(viewResult.ViewData.Model);
    }

    [Fact]
    public async Task CheckProgress_ReturnsViewResult_WithInitialJobLookup()
    {
        // Arrange
        var viewModel = _fixture.Build<SubmitImportRequestViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .With(w => w.JobName, JobNames.RegulatedQualifications.ToString())
                            .With(w => w.JobRunId, Guid.Empty)
                            .Create();
        var oldRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Completed.ToString())
                                    .With(w => w.StartTime, DateTime.Now.AddDays(-1))
                                    .Create();
        var currentRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Running.ToString())
                                    .With(w => w.StartTime, DateTime.Now)
                                    .Create();

        var body = _fixture.Build<GetJobRunsQueryResponse>()
            .With(w => w.JobRuns, new List<JobRun>() { oldRun, currentRun })
            .Create();

        var queryResponse = _fixture.Build<BaseMediatrResponse<GetJobRunsQueryResponse>>()
            .With(w => w.Value, body)
            .Create();

        queryResponse.Success = true;

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunsQuery>(i => i.JobName == viewModel.JobName), default))
                     .ReturnsAsync(queryResponse);

        // Act
        var result = await _controller.CheckProgress(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);
        var model = Assert.IsAssignableFrom<SubmitImportRequestViewModel>(viewResult.ViewData.Model);
        Assert.Equal(currentRun.User, model.UserName);
        Assert.Equal(currentRun.Status, model.Status);
        Assert.Equal(currentRun.StartTime, model.SubmittedTime);
    }

    [Fact]
    public async Task CheckProgress_ReturnsViewResult_SubsequentLookup()
    {
        // Arrange
        var viewModel = _fixture.Build<SubmitImportRequestViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .With(w => w.JobName, JobNames.RegulatedQualifications.ToString())
                            .With(w => w.JobRunId, Guid.NewGuid())
                            .Create();

        var currentRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Running.ToString())
                                    .With(w => w.StartTime, DateTime.Now)
                                    .Create();

        var queryResponse = _fixture.Build<BaseMediatrResponse<GetJobRunByIdQueryResponse>>()
            .With(w => w.Value, currentRun)
            .Create();

        queryResponse.Success = true;

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunByIdQuery>(i => i.Id == viewModel.JobRunId), default))
                     .ReturnsAsync(queryResponse);

        // Act
        var result = await _controller.CheckProgress(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", viewResult.ViewName);
        var model = Assert.IsAssignableFrom<SubmitImportRequestViewModel>(viewResult.ViewData.Model);
        Assert.Equal(currentRun.User, model.UserName);
        Assert.Equal(currentRun.Status, model.Status);
        Assert.Equal(currentRun.StartTime, model.SubmittedTime);
    }

    [Fact]
    public async Task CheckProgress_ReturnsViewResult_Completed()
    {
        // Arrange
        var viewModel = _fixture.Build<SubmitImportRequestViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .With(w => w.JobName, JobNames.RegulatedQualifications.ToString())
                            .With(w => w.JobRunId, Guid.NewGuid())
                            .Create();

        var currentRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Completed.ToString())
                                    .With(w => w.StartTime, DateTime.Now)
                                    .Create();

        var queryResponse = _fixture.Build<BaseMediatrResponse<GetJobRunByIdQueryResponse>>()
            .With(w => w.Value, currentRun)
            .Create();

        queryResponse.Success = true;

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunByIdQuery>(i => i.Id == viewModel.JobRunId), default))
                     .ReturnsAsync(queryResponse);

        // Act
        var result = await _controller.CheckProgress(viewModel);

        // Assert
        var viewResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Complete", viewResult.ActionName);
    }

    [Fact]
    public async Task Complete_ReturnsViewResult()
    {
        // Arrange
        var viewModel = _fixture.Build<CompleteViewModel>()
                            .With(w => w.ImportType, "Regulated Qualifications")
                            .With(w => w.JobName, JobNames.RegulatedQualifications.ToString())
                            .With(w => w.JobRunId, Guid.NewGuid())
                            .Create();

        var currentRun = _fixture.Build<JobRun>()
                                    .With(w => w.Status, JobStatus.Completed.ToString())
                                    .With(w => w.StartTime, DateTime.Now)
                                    .Create();

        var queryResponse = _fixture.Build<BaseMediatrResponse<GetJobRunByIdQueryResponse>>()
            .With(w => w.Value, currentRun)
            .Create();

        queryResponse.Success = true;

        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        _mediatorMock.Setup(m => m.Send(It.Is<GetJobRunByIdQuery>(i => i.Id == viewModel.JobRunId), default))
                     .ReturnsAsync(queryResponse);

        // Act
        var result = await _controller.Complete(viewModel);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<CompleteViewModel>(viewResult.ViewData.Model);
        Assert.Equal(currentRun.User, model.UserName);
        Assert.Equal(currentRun.Status, model.Status);
        Assert.Equal(currentRun.EndTime, model.CompletedTime);
    }

    [Fact]
    public void Pldns_Get_ReturnsUploadViewAndSetsViewBag()
    {
        // Act
        var result = _controller.Pldns();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", viewResult.ViewName);
        Assert.Equal("Import policy last date for new starters (PLDNS) data", _controller.ViewBag.PageTitle);
        Assert.Equal("Pldns", _controller.ViewBag.FormAction);
    }

    [Fact]
    public async Task Pldns_Post_UploadsFile_ThenRedirectsToConfirmImportSelection()
    {
        // Arrange
        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("Pldns.xlsx");
        mockFile.Setup(f => f.ContentType)
            .Returns("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        mockFile.Setup(f => f.OpenReadStream()).Returns(stream);

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var storageLocation = new FileStorageLocation(
            "importfilescontainer",
            "pldns/file-id");

        _fileService.Setup(f =>
                f.UploadAsync(
                    FileCategory.Pldns,
                    null,
                    ImportStoragePaths.PldnsFileName,
                    It.IsAny<string>(),
                    It.IsAny<Stream>(),
                    It.IsAny<string>(),
                    It.IsAny<Guid?>(),
                    It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileUploadResult(Guid.NewGuid(), storageLocation));

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.Pldns, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.Pldns(model);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("ConfirmImportSelection", redirect.ActionName);

        _fileService.Verify(f =>
            f.UploadAsync(
                FileCategory.Pldns,
                null,
                ImportStoragePaths.PldnsFileName,
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Pldns_Post_WhenScanNotConfirmedClean_BlocksAndReturnsUploadView()
    {
        // Arrange
        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("Pldns.xlsx");
        mockFile.Setup(f => f.ContentType)
            .Returns("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        mockFile.Setup(f => f.OpenReadStream()).Returns(stream);

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var storageLocation = new FileStorageLocation(
            "importfilescontainer",
            "pldns/file-id");

        _fileService.Setup(f =>
                f.UploadAsync(
                    FileCategory.Pldns,
                    null,
                    ImportStoragePaths.PldnsFileName,
                    It.IsAny<string>(),
                    It.IsAny<Stream>(),
                    It.IsAny<string>(),
                    It.IsAny<Guid?>(),
                    It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileUploadResult(Guid.NewGuid(), storageLocation));

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.Pldns, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.Pldns(model);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", view.ViewName);
        Assert.False(_controller.ModelState.IsValid);
    }


    [Fact]
    public void DefundingList_Get_ReturnsUploadViewAndSetsViewBag()
    {
        // Act
        var result = _controller.DefundingList();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", viewResult.ViewName);
        Assert.Equal("Import defunding list", _controller.ViewBag.PageTitle);
        Assert.Equal("DefundingList", _controller.ViewBag.FormAction);
    }

    [Fact]
    public async Task DefundingList_Post_UploadsFile_ThenRedirectsToConfirmImportSelection()
    {
        // Arrange
        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("DefundingList.xlsx");
        mockFile.Setup(f => f.ContentType)
            .Returns("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        var stream = new MemoryStream(new byte[] { 4, 5, 6 });
        mockFile.Setup(f => f.OpenReadStream()).Returns(stream);

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var storageLocation = new FileStorageLocation(
            "importfilescontainer",
            "defunding/file-id");

        _fileService
            .Setup(f => f.UploadAsync(
                FileCategory.DefundingList,
                null,
                ImportStoragePaths.DefundingListFileName,
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileUploadResult(Guid.NewGuid(), storageLocation));

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.DefundingList, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.DefundingList(model);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("ConfirmImportSelection", redirect.ActionName);

        _fileService.Verify(f =>
            f.UploadAsync(
                FileCategory.DefundingList,
                null,
                ImportStoragePaths.DefundingListFileName,
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task DefundingList_Post_WhenScanNotConfirmedClean_BlocksAndReturnsUploadView()
    {
        // Arrange
        var userName = "TestUser";
        _userHelpService.Setup(s => s.GetUserDisplayName()).Returns(userName);

        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("DefundingList.xlsx");
        mockFile.Setup(f => f.ContentType)
            .Returns("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");

        var stream = new MemoryStream(new byte[] { 4, 5, 6 });
        mockFile.Setup(f => f.OpenReadStream()).Returns(stream);

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var storageLocation = new FileStorageLocation(
            "importfilescontainer",
            "defunding/file-id");

        _fileService
            .Setup(f => f.UploadAsync(
                FileCategory.DefundingList,
                null,
                ImportStoragePaths.DefundingListFileName,
                It.IsAny<string>(),
                It.IsAny<Stream>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FileUploadResult(Guid.NewGuid(), storageLocation));

        _fileService
            .Setup(f => f.WaitForCleanFileAsync(FileCategory.DefundingList, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.DefundingList(model);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", view.ViewName);
        Assert.False(_controller.ModelState.IsValid);
    }

    [Fact]
    public void SelectImport_InvalidModel_ReturnsIndexView()
    {
        var model = _fixture.Create<ImportRequestViewModel>();
        _controller.ModelState.AddModelError("ImportType", "Required");

        var result = _controller.SelectImport(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Index", view.ViewName);
    }


    [Fact]
    public void SelectImport_DefundingList_Redirects()
    {
        var model = _fixture.Build<ImportRequestViewModel>()
            .With(m => m.ImportType, "Defunding list")
            .Create();

        var result = _controller.SelectImport(model);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("DefundingList", redirect.ActionName);
    }

    [Fact]
    async Task ConfirmImportSelection_Post_InvalidModel_ReturnsView()
    {
        var model = _fixture.Create<ConfirmImportRequestViewModel>();
        _controller.ModelState.AddModelError("ImportType", "Required");

        var result = await _controller.ConfirmImportSelection(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal(nameof(ImportController.ConfirmImportSelection), view.ViewName);
    }

    [Fact]
    public async Task ConfirmImportSelection_RequestJobRunThrows_RedirectsWithTempData()
    {
        var model = _fixture.Build<ConfirmImportRequestViewModel>()
            .With(m => m.ImportType, "Regulated Qualifications")
            .Create();

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<RequestJobRunCommand>(), default))
            .ThrowsAsync(new Exception("Boom"));

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetJobRunsQuery>(), default))
            .ReturnsAsync(new BaseMediatrResponse<GetJobRunsQueryResponse>
            {
                Success = true,
                Value = new GetJobRunsQueryResponse()
            });

        var result = await _controller.ConfirmImportSelection(model);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("ConfirmImportSelection", redirect.ActionName);
    }

    [Fact]
    public async Task CheckProgress_WhenMediatorThrows_SetsTempData()
    {
        var model = _fixture.Create<SubmitImportRequestViewModel>();

        _mediatorMock
            .Setup(m => m.Send(It.IsAny<GetJobRunsQuery>(), default))
            .ThrowsAsync(new Exception("Boom"));

        var result = await _controller.CheckProgress(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("SubmitImportRequest", view.ViewName);
    }

    [Fact]
    public async Task Pldns_Post_InvalidFileType_ReturnsViewWithError()
    {
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("bad.txt");
        mockFile.Setup(f => f.OpenReadStream())
            .Returns(new MemoryStream(new byte[] { 1 }));

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var result = await _controller.Pldns(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", view.ViewName);
    }

    [Fact]
    public async Task Pldns_Post_FileTooLarge_ReturnsViewWithError()
    {
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.FileName).Returns("Pldns.xlsx");

        var oversizedStream = new MemoryStream(new byte[20 * 1024 * 1024]);
        mockFile.Setup(f => f.OpenReadStream()).Returns(oversizedStream);

        var model = _fixture.Build<UploadImportFileViewModel>()
            .With(m => m.File, mockFile.Object)
            .Create();

        var result = await _controller.Pldns(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("UploadImportFile", view.ViewName);
    }

    [Fact]
    public void SelectImport_Pldns_RedirectsToPldnsAction()
    {
        // Arrange
        var viewModel = new ImportRequestViewModel
        {
            ImportType = "Pldns" // exact string checked in controller
        };

        // Act
        var result = _controller.SelectImport(viewModel);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);

        Assert.Multiple(() =>
        {
            Assert.Equal("Pldns", redirect.ActionName);
            Assert.Null(redirect.ControllerName); // same controller
            Assert.Null(redirect.RouteValues);    // no route values expected
        });
    }

}
