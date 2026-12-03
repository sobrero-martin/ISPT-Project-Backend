using BD.Entities;
using DTO.DTOs.CareerDTO;
using DTO.DTOs.DTO_Response;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.Careers;

namespace ISPT_Project_Backend.Server.Controllers
{
    [ApiController]
    [Route("api-v1/careers")]
    public class CareerController : ControllerBase
    {
        private readonly ICareerRepository careerRepository;

        public CareerController(ICareerRepository careerRepository)
        {
            this.careerRepository = careerRepository;
        }

        [HttpGet]
        [Authorize(Roles = "Directivo,Preceptor")]
        public async Task<ActionResult<ResponseDTO<List<CareerReadDTO>>>> GetFull()
        {
            var response = await careerRepository.GetFull();
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpGet("{id:long}")]
        [Authorize(Roles = "Directivo,Preceptor")]
        public async Task<ActionResult<ResponseDTO<CareerReadDTO>>> GetById(long id)
        {
            var response = await careerRepository.GetById(id);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPost]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<int>>> Post(CareerPostDTO careerPostDTO)
        {
            var response = await careerRepository.Post(careerPostDTO);
            return StatusCode((int)response.StatusCode, response);
        }

        [HttpPut("{id:long}")]
        [Authorize(Roles = "Directivo")]
        public async Task<ActionResult<ResponseDTO<string>>> Put(long id, CareerPostDTO careerPostDTO)
        {
            var response = await careerRepository.Put(id, careerPostDTO);
            return StatusCode((int)response.StatusCode, response);
        }

    }
}