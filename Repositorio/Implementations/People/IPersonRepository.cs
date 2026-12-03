using DTO.DTOs.DTO_Response;
using DTO.DTOs.PersonDTO;

namespace Repositorio.Repository;

public interface IPersonRepository
{
    public Task<ResponseDTO<PersonReadDTO>> GetPerson(long id);
    public Task<ResponseDTO<ContactReadDTO>> GetContactByPersonId(long id);
    public Task<ResponseDTO<ObservationReadDTO>> GetObservationByPersonId(long id);
    public Task<ResponseDTO<string>> AddPerson(PersonPostDTO personDTO);
    public Task<ResponseDTO<string>> AddRoleToPerson(PersonWithCUIL personWithCUIL);
    public Task<ResponseDTO<string>> EditPerson(PersonPostDTO personDTO);
    public Task<ResponseDTO<string>> EditContact(ContactPostDTO contactDTO);
    public Task<ResponseDTO<string>> EditObservation(ObservationPostDTO observationDTO);
}
