using Microsoft.AspNetCore.Mvc;
using Motor_API_Prozy.Model;
using System.Net;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Motor_API_Prozy.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class VehicleController : ControllerBase
    {
        private readonly IHttpClientFactory _httpFac;
        private readonly IConfiguration _conf;

        public VehicleController(IHttpClientFactory httpFac, IConfiguration conf)
        {
            _httpFac = httpFac;
            _conf = conf;
        }

        [ProducesResponseType(typeof(Vehicle), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
        [ProducesResponseType(StatusCodes.Status502BadGateway)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        [ProducesResponseType(StatusCodes.Status504GatewayTimeout)]
        [HttpGet("{plate}")]
        public async Task<IActionResult> GetVehicle(string plate)
        {
            plate = Regex.Replace(plate, @"\s+", "").ToUpperInvariant();

            if (!Regex.IsMatch(plate, "^[A-Z0-9]{2,7}$"))
            {
                return BadRequest("Ugyldig nummerplade.");
            }

            var apiKey = _conf["MotorApi:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return StatusCode(
                  503, "Nummerpladeopslag er ikke konfigureret.");
            }

            var client = _httpFac.CreateClient("MotorApi");

            using var request = new HttpRequestMessage(
              HttpMethod.Get,
              "vehicles/" + Uri.EscapeDataString(plate));

            request.Headers.Add("X-AUTH-TOKEN", apiKey);

            try
            {
                using var response = await client.SendAsync(request);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return NotFound("Nummerpladen blev ikke fundet.");
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return StatusCode(
                      429, "Den daglige grænse for opslag er nået.");
                }

                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(
                      502, "MotorAPI kunne ikke gennemføre opslaget.");
                }

                var vehicle =
                  await response.Content.ReadFromJsonAsync<JsonObject>();

                if (vehicle == null)
                {
                    return StatusCode(
                      502, "MotorAPI returnerede et tomt svar.");
                }

                return Ok(new Vehicle
                {
                    Make = vehicle["make"]?.GetValue<string>(),
                    Model = vehicle["model"]?.GetValue<string>(),
                    InspectionDate =
                    vehicle["mot_info"]?["date"]?.GetValue<string>()
                });
            }
            catch (HttpRequestException)
            {
                return StatusCode(502, "MotorAPI kunne ikke kontaktes.");
            }
            catch (TaskCanceledException)
            {
                return StatusCode(504, "Opslaget tog for lang tid.");
            }
            catch (JsonException)
            {
                return StatusCode(502, "MotorAPI returnerede et ugyldigt svar.");
            }
        }
    }
}
