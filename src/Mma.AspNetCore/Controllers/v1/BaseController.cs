namespace Mma.AspNetCore.Controllers.v1
{
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiVersion(1.0)]
    [ApiController]
    [LoggingFilter]
    public class BaseController : ControllerBase
    {
        private Mma.AspNetCore.Services.Translator _translator;
        public BaseController(Mma.AspNetCore.Services.Translator translator)
        {
            _translator = translator;
        }


        protected string Language
        {
            get
            {
                var lang = string.IsNullOrWhiteSpace(HttpContext.Request.Headers["Accept-Language"]) ?
                    "en" : HttpContext.Request.Headers["Accept-Language"].ToString();
                return lang;

            }
        }

        protected ResultViewModel<T> HandleHttpException<T>(HttpException exception)
        {
            var result = new ResultViewModel<T>
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = (JsonConvert.DeserializeObject<List<string>>(exception.Message) ?? new List<string>())
                    .Select(m => _translator.Translate(m, Language)).ToList()
            };

            return result;
        }

        protected AcknowledgeViewModel HandleHttpException(HttpException exception)
        {
            var result = new AcknowledgeViewModel
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = (JsonConvert.DeserializeObject<List<string>>(exception.Message) ?? new List<string>())
                    .Select(m => _translator.Translate(m, Language)).ToList()
            };

            return result;
        }

        protected IActionResult ToActionResult(Result result)
        {
            if (result.IsSuccess)
            {
                return NoContent();
            }

            return ToProblemResult(result.Error);
        }

        protected IActionResult ToActionResult<T>(Result<T> result)
        {
            if (result.IsSuccess)
            {
                return Ok(result.Value);
            }

            return ToProblemResult(result.Error);
        }

        private ObjectResult ToProblemResult(Error error)
        {
            var statusCode = error.Type switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.Problem => StatusCodes.Status400BadRequest,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status500InternalServerError
            };

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = error.Code,
                Detail = error.Description
            };

            if (error is ValidationError validationError)
            {
                problem.Extensions["errors"] = validationError.Errors;
            }

            return new ObjectResult(problem) { StatusCode = statusCode };
        }

        protected IActionResult RequestCanceled()
        {

            return BadRequest(new
            {
                IsSuccess = false,
                Messages = new[] { _translator.Translate(ResourcesKeys.REQUEST_CANCELED, Language) }
            });

        }
    }
}
