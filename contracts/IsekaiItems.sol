// SPDX-License-Identifier: MIT
pragma solidity ^0.8.24;

import "@openzeppelin/contracts/token/ERC1155/ERC1155.sol";
import "@openzeppelin/contracts/access/Ownable.sol";
import "@openzeppelin/contracts/token/ERC1155/extensions/ERC1155Supply.sol";
import "@openzeppelin/contracts/utils/Strings.sol";

contract IsekaiItems is ERC1155, Ownable, ERC1155Supply {
    string public name = "ISEKAI-IT Game Items";
    string public symbol = "ISKI";

    // Daftar ID Item Game (sesuaikan dengan kebutuhan inventaris tim)
    uint256 public constant HEALTH_POTION = 1;
    uint256 public constant IRON_SWORD = 2;
    uint256 public constant MAGIC_SCROLL = 3;

    event ItemMinted(address indexed to, uint256 indexed id, uint256 amount);
    event BatchItemsMinted(address indexed to, uint256[] ids, uint256[] amounts);

    constructor(
        string memory baseURI,
        address initialOwner
    ) ERC1155(baseURI) Ownable(initialOwner) {}

    /// @notice Memperbarui Base URI IPFS jika metadata aset diperbarui
    function setURI(string memory newuri) external onlyOwner {
        _setURI(newuri);
    }

    /// @notice Mint satu jenis item ke alamat wallet pemain
    function mint(
        address account,
        uint256 id,
        uint256 amount,
        bytes memory data
    ) external onlyOwner {
        _mint(account, id, amount, data);
        emit ItemMinted(account, id, amount);
    }

    /// @notice Mint beberapa jenis item sekaligus dalam satu transaksi
    function mintBatch(
        address to,
        uint256[] memory ids,
        uint256[] memory amounts,
        bytes memory data
    ) external onlyOwner {
        _mintBatch(to, ids, amounts, data);
        emit BatchItemsMinted(to, ids, amounts);
    }

    /// @notice Mengembalikan URL metadata JSON lengkap per ID (contoh: ipfs://CID/1.json)
    function uri(uint256 tokenId) public view override returns (string memory) {
        return
            string(
                abi.encodePacked(
                    super.uri(tokenId),
                    Strings.toString(tokenId),
                    ".json"
                )
            );
    }

    /// @dev Override wajib untuk pencatatan totalSupply pada OpenZeppelin 5.0.2
    function _update(
        address from,
        address to,
        uint256[] memory ids,
        uint256[] memory values
    ) internal override(ERC1155, ERC1155Supply) {
        super._update(from, to, ids, values);
    }
}
