
document.addEventListener("DOMContentLoaded", function () {

    const tableBody = document.getElementById("studentTableBody");
    const studentModalElement = document.getElementById("studentModal");
    const studentModal = new bootstrap.Modal(studentModalElement);

    const studentForm = document.getElementById("studentForm");

    const btnAdd = document.getElementById("btnAdd");
    const btnSave = document.getElementById("btnSave");

    const alertMessage = document.getElementById("alertMessage");

    const token = document.querySelector(
        '#antiForgeryForm input[name="__RequestVerificationToken"]'
    ).value;

    let isEdit = false;

    const urls = {
        getStudents: "/Student/GetStudents",
        getFaculties: "/Student/GetFaculties",
        create: "/Student/CreateAjax",
        edit: "/Student/EditAjax",
        delete: "/Student/DeleteAjax"
    };

    // ======================================
    // HIỂN THỊ THÔNG BÁO
    // ======================================
    function showMessage(message, type = "success") {

        alertMessage.innerHTML = "";

        const alert = document.createElement("div");
        alert.className = `alert alert-${type} alert-dismissible fade show`;

        const content = document.createElement("span");
        content.textContent = message;

        const closeButton = document.createElement("button");
        closeButton.type = "button";
        closeButton.className = "btn-close";
        closeButton.setAttribute("data-bs-dismiss", "alert");

        alert.appendChild(content);
        alert.appendChild(closeButton);

        alertMessage.appendChild(alert);
    }

    // ======================================
    // GỬI REQUEST AJAX
    // ======================================
    async function sendRequest(url, data = null) {

        const options = {
            method: data ? "POST" : "GET",
            headers: {}
        };

        if (data) {

            data.set("__RequestVerificationToken", token);

            options.headers["Content-Type"] =
                "application/x-www-form-urlencoded; charset=UTF-8";

            options.headers["RequestVerificationToken"] = token;

            options.body = new URLSearchParams(data).toString();
        }

        const response = await fetch(url, options);

        let result;

        try {
            result = await response.json();
        }
        catch {
            throw new Error("Máy chủ trả về dữ liệu không hợp lệ.");
        }

        if (!response.ok) {

            const errorMessage = result.message
                || "Có lỗi xảy ra khi xử lý yêu cầu.";

            throw new Error(errorMessage);
        }

        return result;
    }

    // ======================================
    // TẢI DANH SÁCH SINH VIÊN
    // ======================================
    async function loadStudents() {

        try {

            tableBody.innerHTML = `
                <tr>
                    <td colspan="5" class="text-center">
                        Đang tải dữ liệu...
                    </td>
                </tr>
            `;

            const result = await sendRequest(urls.getStudents);

            tableBody.innerHTML = "";

            if (!result.data || result.data.length === 0) {

                tableBody.innerHTML = `
                    <tr>
                        <td colspan="5" class="text-center">
                            Chưa có sinh viên.
                        </td>
                    </tr>
                `;

                return;
            }

            result.data.forEach((student, index) => {

                const row = document.createElement("tr");

                const values = [
                    index + 1,
                    student.studentCode,
                    student.fullName,
                    student.facultyName
                ];

                values.forEach(value => {

                    const cell = document.createElement("td");
                    cell.textContent = value ?? "";

                    row.appendChild(cell);
                });

                // CỘT THAO TÁC
                const actionCell = document.createElement("td");

                const editButton = document.createElement("button");
                editButton.type = "button";
                editButton.className = "btn btn-warning btn-sm me-1";
                editButton.textContent = "Sửa";

                editButton.addEventListener("click", function () {
                    openEditModal(student);
                });

                const deleteButton = document.createElement("button");
                deleteButton.type = "button";
                deleteButton.className = "btn btn-danger btn-sm";
                deleteButton.textContent = "Xóa";

                deleteButton.addEventListener("click", function () {
                    deleteStudent(student.studentCode);
                });

                actionCell.appendChild(editButton);
                actionCell.appendChild(deleteButton);

                row.appendChild(actionCell);

                tableBody.appendChild(row);
            });

        }
        catch (error) {

            tableBody.innerHTML = `
                <tr>
                    <td colspan="5" class="text-center text-danger">
                        Không thể tải danh sách sinh viên.
                    </td>
                </tr>
            `;

            showMessage(error.message, "danger");
        }
    }

    // ======================================
    // TẢI DANH SÁCH KHOA
    // ======================================
    async function loadFaculties(selectedFaculty = "") {

        const select = document.getElementById("FacultyId");

        select.innerHTML = `
            <option value="">-- Chọn khoa --</option>
        `;

        const result = await sendRequest(urls.getFaculties);

        result.data.forEach(faculty => {

            const option = document.createElement("option");

            option.value = faculty.facultyId;
            option.textContent = faculty.facultyName;

            select.appendChild(option);
        });

        select.value = selectedFaculty;
    }

    // ======================================
    // XÓA LỖI VALIDATION
    // ======================================
    function clearErrors() {

        document.getElementById("FullNameError").textContent = "";
        document.getElementById("FacultyIdError").textContent = "";
    }

    // ======================================
    // MỞ MODAL THÊM
    // ======================================
    btnAdd.addEventListener("click", async function () {

        isEdit = false;

        studentForm.reset();
        clearErrors();

        document.getElementById("StudentCode").value = "";

        document.getElementById("studentModalLabel").textContent =
            "Thêm sinh viên";

        document.getElementById("studentCodeInfo").textContent =
            "Mã sinh viên sẽ được hệ thống tự động tạo.";

        btnSave.disabled = false;
        btnSave.textContent = "Thêm sinh viên";

        try {

            await loadFaculties();

            studentModal.show();

        }
        catch (error) {

            showMessage(error.message, "danger");
        }
    });

    // ======================================
    // MỞ MODAL SỬA
    // ======================================
    async function openEditModal(student) {

        isEdit = true;

        studentForm.reset();
        clearErrors();

        document.getElementById("StudentCode").value =
            student.studentCode;

        document.getElementById("FullName").value =
            student.fullName;

        document.getElementById("studentModalLabel").textContent =
            "Sửa thông tin sinh viên";

        document.getElementById("studentCodeInfo").textContent =
            "Mã sinh viên: " + student.studentCode;

        btnSave.disabled = false;
        btnSave.textContent = "Lưu thay đổi";

        try {

            await loadFaculties(student.facultyId);

            studentModal.show();

        }
        catch (error) {

            showMessage(error.message, "danger");
        }
    }

    // ======================================
    // LƯU THÔNG TIN - CREATE / EDIT
    // ======================================
    btnSave.addEventListener("click", async function () {

        clearErrors();

        const fullName = document.getElementById("FullName").value.trim();

        const facultyId = document.getElementById("FacultyId").value;

        if (!fullName) {

            document.getElementById("FullNameError").textContent =
                "Họ và tên không được để trống.";

            return;
        }

        if (!facultyId) {

            document.getElementById("FacultyIdError").textContent =
                "Vui lòng chọn khoa.";

            return;
        }

        const formData = new URLSearchParams();

        formData.append("FullName", fullName);
        formData.append("FacultyId", facultyId);

        let url;

        if (isEdit) {

            formData.append(
                "StudentCode",
                document.getElementById("StudentCode").value
            );

            url = urls.edit;

        }
        else {

            url = urls.create;

        }

        try {

            btnSave.disabled = true;
            btnSave.textContent = "Đang lưu...";

            const result = await sendRequest(url, formData);

            studentModal.hide();

            showMessage(result.message, "success");

            await loadStudents();

        }
        catch (error) {

            showMessage(error.message, "danger");

            btnSave.disabled = false;
            btnSave.textContent = isEdit
                ? "Lưu thay đổi"
                : "Thêm sinh viên";

        }

    });

    // ======================================
    // XÓA SINH VIÊN
    // ======================================
    async function deleteStudent(studentCode) {

        const confirmed = confirm(
            "Bạn có chắc chắn muốn xóa sinh viên " +
            studentCode + " không?"
        );

        if (!confirmed) return;

        const formData = new URLSearchParams();

        formData.append("id", studentCode);

        try {

            const result = await sendRequest(
                urls.delete,
                formData
            );

            showMessage(result.message, "success");

            await loadStudents();

        }
        catch (error) {

            showMessage(error.message, "danger");

        }
    }

    // ======================================
    // KHỞI TẠO
    // ======================================
    loadStudents();

});
