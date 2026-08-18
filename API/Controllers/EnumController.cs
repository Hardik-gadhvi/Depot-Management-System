using Core.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{

    [ApiController]
    [Route("api/enums")]
    [Authorize]
    public class EnumController : ControllerBase
    {
        [HttpGet("purchase-request-status")]
        public IActionResult GetPurchaseRequestStatus()
        {
            return Ok(Enum.GetValues(typeof(PurchaseRequestStatus))
                .Cast<PurchaseRequestStatus>()
                .Select(x => new
                {
                    Id = (int)x,
                    Name = x.ToString()
                }));
        }

        [HttpGet("transaction-types")]
        public IActionResult GetTransactionTypes()
        {
            return Ok(Enum.GetValues(typeof(TransactionType))
                .Cast<TransactionType>()
                .Select(x => new
                {
                    Id = (int)x,
                    Name = x.ToString()
                }));
        }
    }

}
